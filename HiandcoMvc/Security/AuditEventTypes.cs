namespace HiandcoMvc.Security;

public static class AuditEventTypes
{
    public const string AuthLoginSuccess = "Auth.Login.Success";
    public const string AuthLoginFailed = "Auth.Login.Failed";
    public const string AuthLogoutSuccess = "Auth.Logout.Success";
    public const string UserRegisterSuccess = "User.Register.Success";
    public const string UserRegisterFailed = "User.Register.Failed";
    public const string UserCreated = "User.Created";
    public const string UserCreationFailed = "User.Creation.Failed";
    public const string UserUpdated = "User.Updated";
    public const string UserUpdateFailed = "User.Update.Failed";
    public const string UserDeleted = "User.Deleted";
    public const string UserDeleteFailed = "User.Delete.Failed";
    public const string AuditLogViewed = "Audit.Log.Viewed";
    public const string UserManagementViewed = "User.Management.Viewed";
    public const string UserRoleChanged = "User.Role.Changed";
    public const string UserRoleChangeFailed = "User.Role.ChangeFailed";
    public const string PermissionManagementViewed = "Permission.Management.Viewed";
    public const string PermissionCreated = "Permission.Created";
    public const string PermissionDeleted = "Permission.Deleted";
    public const string PermissionUpdated = "Permission.Updated";
    public const string PermissionOperationFailed = "Permission.Operation.Failed";
    public const string SecurityUnauthorized = "Security.Unauthorized";
    public const string SecurityForbidden = "Security.Forbidden";
    public const string WebRequestSuccess = "Web.Request.Success";
    public const string WebRequestFailed = "Web.Request.Failed";
    public const string SupplierOnboardingSuccess = "Supplier.Onboarding.Success";
    public const string SupplierOnboardingFailed = "Supplier.Onboarding.Failed";
    public const string BrandDeleteSuccess = "Brand.Delete.Success";
    public const string BrandDeleteFailed = "Brand.Delete.Failed";

    public const string ProductCreated = "Product.Created";
    public const string ProductCreateFailed = "Product.Create.Failed";
    public const string ProductUpdated = "Product.Updated";
    public const string ProductUpdateFailed = "Product.Update.Failed";
    public const string ProductDeleted = "Product.Deleted";
    public const string ProductDeleteFailed = "Product.Delete.Failed";
    public const string ProductSynced = "Product.Synced";
    public const string ProductSyncFailed = "Product.Sync.Failed";

}

