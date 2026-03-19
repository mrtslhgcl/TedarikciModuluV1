namespace HiandcoMvc.Security;

public static class AuditEventTypes
{
    public const string AuthLoginSuccess = "Auth.Login.Success";
    public const string AuthLoginFailed = "Auth.Login.Failed";
    public const string AuthLogoutSuccess = "Auth.Logout.Success";
    public const string UserRegisterSuccess = "User.Register.Success";
    public const string UserRegisterFailed = "User.Register.Failed";
    public const string AuditLogViewed = "Audit.Log.Viewed";
    public const string SecurityUnauthorized = "Security.Unauthorized";
    public const string SecurityForbidden = "Security.Forbidden";
    public const string WebRequestSuccess = "Web.Request.Success";
    public const string WebRequestFailed = "Web.Request.Failed";
}
