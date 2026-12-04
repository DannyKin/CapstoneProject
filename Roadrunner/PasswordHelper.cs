using System.Security.Cryptography;

namespace Roadrunner;

public static class PasswordHelper
{
    public static string GenerateSalt()
    {
        return Convert.ToBase64String(
            RandomNumberGenerator.GetBytes(32));
    }

    public static string HashPassword(string password, string salt)
    {
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            Convert.FromBase64String(salt),
            600000,
            HashAlgorithmName.SHA256,
            32);

        return Convert.ToBase64String(hash);
    }

    public static bool VerifyPassword(
        string password, string salt, string storedHash)
    {
        string enteredHash = HashPassword(password, salt);

        return CryptographicOperations.FixedTimeEquals(
            Convert.FromBase64String(enteredHash),
            Convert.FromBase64String(storedHash));
    }
}
