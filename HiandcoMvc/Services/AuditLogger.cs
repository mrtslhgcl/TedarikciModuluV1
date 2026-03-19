using HiandcoMvc.Data;
using HiandcoMvc.Models;

namespace HiandcoMvc.Services;

public class AuditLogger : IAuditLogger
{
    private readonly AppDbContext _dbContext;

    public AuditLogger(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task LogAsync(AuditLog log, CancellationToken cancellationToken = default)
    {
        _dbContext.AuditLogs.Add(log);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
