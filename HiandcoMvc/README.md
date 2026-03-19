# HiandcoMvc

ASP.NET Core MVC (`net10.0`) tabanlı başlangıç projesi.

## İçerik

- Cookie tabanlı giriş/çıkış sistemi
- `PasswordHasher` ile şifre hashleme
- SQLite veritabanı (`hiandco.db`)
- Kullanıcı tablosu (`Users`)
- Audit log tablosu (`AuditLogs`)
- Tüm MVC action çağrıları için DB loglama (kullanıcı, işlem, zaman, sonuç)

## Çalıştırma

```powershell
dotnet restore
dotnet build
dotnet run
```

Uygulama açıldığında ilk kullanıcıyı `Kayıt Ol` ekranından oluşturabilirsiniz.

## Önemli Dosyalar

- `Program.cs`: DI, auth, DbContext, global audit filter
- `Data/AppDbContext.cs`: EF Core context + tablo konfigürasyonları
- `Controllers/AccountController.cs`: login/register/logout
- `Filters/RequestAuditFilter.cs`: global request audit loglama
- `Controllers/LogsController.cs`: log görüntüleme
