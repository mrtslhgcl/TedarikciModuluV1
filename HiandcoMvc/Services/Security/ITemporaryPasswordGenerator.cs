namespace HiandcoMvc.Services.Security;

public interface ITemporaryPasswordGenerator
{
    string Generate(int length = 12);
}
