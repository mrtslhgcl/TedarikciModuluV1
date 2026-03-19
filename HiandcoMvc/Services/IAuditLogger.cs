using HiandcoMvc.Models;

namespace HiandcoMvc.Services;

public interface IAuditLogger
{
    Task LogAsync(AuditLog log, CancellationToken cancellationToken = default);
}
