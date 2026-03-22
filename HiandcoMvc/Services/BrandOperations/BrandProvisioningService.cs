using System.Globalization;
using System.Text;
using HiandcoMvc.Data;
using HiandcoMvc.Models;
using HiandcoMvc.Security;
using HiandcoMvc.Services.Security;
using HiandcoMvc.Services.Ticimax;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HiandcoMvc.Services.BrandOperations;

public class BrandProvisioningService : IBrandProvisioningService
{
    private readonly AppDbContext _dbContext;
    private readonly ITicimaxProvisioningGateway _ticimaxProvisioningGateway;
    private readonly IPasswordHasher<AppUser> _passwordHasher;
    private readonly ITemporaryPasswordGenerator _temporaryPasswordGenerator;

    public BrandProvisioningService(
        AppDbContext dbContext,
        ITicimaxProvisioningGateway ticimaxProvisioningGateway,
        IPasswordHasher<AppUser> passwordHasher,
        ITemporaryPasswordGenerator temporaryPasswordGenerator)
    {
        _dbContext = dbContext;
        _ticimaxProvisioningGateway = ticimaxProvisioningGateway;
        _passwordHasher = passwordHasher;
        _temporaryPasswordGenerator = temporaryPasswordGenerator;
    }

    public async Task<BrandProvisioningResult> ProvisionAsync(
        BrandProvisioningRequest request,
        int? createdByUserId,
        string? createdByUserName,
        CancellationToken cancellationToken = default)
    {
        var normalizedBrandName = request.BrandName.Trim();
        var normalizedEmail = request.ContactEmail.Trim().ToLowerInvariant();
        var normalizedFirstName = request.ContactFirstName.Trim();
        var normalizedLastName = request.ContactLastName.Trim();

        if (string.IsNullOrWhiteSpace(normalizedBrandName))
        {
            throw new InvalidOperationException("Brand name is required.");
        }

        if (string.IsNullOrWhiteSpace(normalizedEmail))
        {
            throw new InvalidOperationException("Contact email is required.");
        }

        var existingSuccessfulRecord = await _dbContext.SupplierOnboardingRecords
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.BrandName.ToLower() == normalizedBrandName.ToLower() && x.Status == "Success",
                cancellationToken);

        if (existingSuccessfulRecord is not null)
        {
            throw new InvalidOperationException(
                $"'{normalizedBrandName}' brand was already provisioned before.");
        }

        var onboardingRecord = new SupplierOnboardingRecord
        {
            BrandName = normalizedBrandName,
            ContactEmail = normalizedEmail,
            ContactFirstName = normalizedFirstName,
            ContactLastName = normalizedLastName,
            Status = "Pending",
            CreatedByUserId = createdByUserId,
            CreatedByUserName = createdByUserName,
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        };

        _dbContext.SupplierOnboardingRecords.Add(onboardingRecord);
        await _dbContext.SaveChangesAsync(cancellationToken);

        try
        {
            var ticimaxBrandId = await _ticimaxProvisioningGateway.CreateBrandAsync(
                normalizedBrandName,
                cancellationToken);

            onboardingRecord.TicimaxBrandId = ticimaxBrandId;
            onboardingRecord.UpdatedAtUtc = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync(cancellationToken);

            var ticimaxSupplierId = await _ticimaxProvisioningGateway.CreateSupplierAsync(
                normalizedBrandName,
                normalizedEmail,
                cancellationToken);

            onboardingRecord.TicimaxSupplierId = ticimaxSupplierId;
            onboardingRecord.UpdatedAtUtc = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync(cancellationToken);

            var uniqueUserName = await GenerateUniqueUserNameAsync(
                normalizedEmail,
                normalizedFirstName,
                normalizedLastName,
                normalizedBrandName,
                cancellationToken);

            var temporaryPassword = _temporaryPasswordGenerator.Generate();

            var appUser = new AppUser
            {
                UserName = uniqueUserName,
                Email = normalizedEmail,
                Role = AppRoles.User,
                CreatedAtUtc = DateTime.UtcNow
            };

            appUser.PasswordHash = _passwordHasher.HashPassword(appUser, temporaryPassword);

            _dbContext.Users.Add(appUser);
            await _dbContext.SaveChangesAsync(cancellationToken);

            onboardingRecord.LocalUserId = appUser.Id;
            onboardingRecord.LocalUserName = appUser.UserName;
            onboardingRecord.Status = "Success";
            onboardingRecord.ErrorMessage = null;
            onboardingRecord.UpdatedAtUtc = DateTime.UtcNow;

            await _dbContext.SaveChangesAsync(cancellationToken);

            return new BrandProvisioningResult
            {
                OnboardingRecordId = onboardingRecord.Id,
                BrandName = normalizedBrandName,
                TicimaxBrandId = ticimaxBrandId,
                TicimaxSupplierId = ticimaxSupplierId,
                LocalUserId = appUser.Id,
                LocalUserName = appUser.UserName,
                TemporaryPassword = temporaryPassword
            };
        }
        catch (Exception ex)
        {
            onboardingRecord.Status = "Failed";
            onboardingRecord.ErrorMessage = TrimToLength(ex.Message, 1900);
            onboardingRecord.UpdatedAtUtc = DateTime.UtcNow;

            await _dbContext.SaveChangesAsync(cancellationToken);
            throw;
        }
    }

    public async Task DeprovisionAsync(
        int onboardingRecordId,
        CancellationToken cancellationToken = default)
    {
        var record = await _dbContext.SupplierOnboardingRecords
            .FirstOrDefaultAsync(x => x.Id == onboardingRecordId, cancellationToken);

        if (record is null)
        {
            throw new InvalidOperationException("Onboarding kaydı bulunamadı.");
        }

        // 1. Ticimax'tan markayı sil
        if (record.TicimaxBrandId.HasValue && record.TicimaxBrandId.Value > 0)
        {
            try
            {
                await _ticimaxProvisioningGateway.DeleteBrandAsync(
                    record.TicimaxBrandId.Value, cancellationToken);
            }
            catch (Exception)
            {
                // Ticimax hatası lokal silmeyi engellemez, devam et
            }
        }

        // 2. Ticimax'tan tedarikçiyi sil
        if (record.TicimaxSupplierId.HasValue && record.TicimaxSupplierId.Value > 0)
        {
            try
            {
                await _ticimaxProvisioningGateway.DeleteSupplierAsync(
                    record.TicimaxSupplierId.Value, cancellationToken);
            }
            catch (Exception)
            {
                // Ticimax hatası lokal silmeyi engellemez, devam et
            }
        }

        // 3. Lokal kullanıcıyı sil
        if (record.LocalUserId.HasValue)
        {
            var localUser = await _dbContext.Users
                .FirstOrDefaultAsync(x => x.Id == record.LocalUserId.Value, cancellationToken);

            if (localUser is not null)
            {
                _dbContext.Users.Remove(localUser);
            }
        }

        // 4. Onboarding kaydını sil
        _dbContext.SupplierOnboardingRecords.Remove(record);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task<string> GenerateUniqueUserNameAsync(
        string email,
        string firstName,
        string lastName,
        string brandName,
        CancellationToken cancellationToken)
    {
        var emailPrefix = email.Split('@', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        var baseName =
            SanitizeForUserName(emailPrefix) ??
            SanitizeForUserName($"{firstName}.{lastName}") ??
            SanitizeForUserName(brandName) ??
            "user";

        var candidate = baseName;
        var counter = 1;

        while (await _dbContext.Users.AnyAsync(x => x.UserName == candidate, cancellationToken))
        {
            counter++;
            candidate = $"{baseName}{counter}";
        }

        return candidate;
    }

    private static string? SanitizeForUserName(string? rawValue)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return null;
        }

        var normalized = rawValue.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder();

        foreach (var character in normalized)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(character);
            if (category == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsLetterOrDigit(character))
            {
                builder.Append(char.ToLowerInvariant(character));
                continue;
            }

            if (character is '.' or '_' or '-')
            {
                builder.Append(character);
            }
        }

        var value = builder.ToString().Trim('.', '_', '-');

        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static string TrimToLength(string value, int maxLength)
    {
        if (string.IsNullOrEmpty(value) || value.Length <= maxLength)
        {
            return value;
        }

        return value[..maxLength];
    }
}
