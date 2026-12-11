namespace Hotel.Core.Services;

public interface IPasswordService
{
    string Hash(string password);
    bool Verify(string password, string hash);
}

public sealed class PasswordService : IPasswordService
{
    public string Hash(string password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(password);
        if (System.Text.Encoding.UTF8.GetByteCount(password) > 72)
            throw new ArgumentException("BCrypt accepte au maximum 72 octets.");
        return BCrypt.Net.BCrypt.HashPassword(password);
    }

    public bool Verify(string password, string hash) =>
        !string.IsNullOrEmpty(password) && !string.IsNullOrEmpty(hash) &&
        System.Text.Encoding.UTF8.GetByteCount(password) <= 72 && BCrypt.Net.BCrypt.Verify(password, hash);
}
