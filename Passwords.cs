using System.Security.Cryptography;

namespace EquipmentProgress;

public static class Passwords
{
    private const int Iterations = 210_000;

    public static (string Salt, string Hash) Create(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(16);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(
            password, salt, Iterations, HashAlgorithmName.SHA256, 32);
        return (Convert.ToBase64String(salt), Convert.ToBase64String(hash));
    }

    public static bool Check(string password, string salt, string expectedHash)
    {
        byte[] calculated = Rfc2898DeriveBytes.Pbkdf2(
            password, Convert.FromBase64String(salt), Iterations,
            HashAlgorithmName.SHA256, 32);
        return CryptographicOperations.FixedTimeEquals(
            calculated, Convert.FromBase64String(expectedHash));
    }
}
