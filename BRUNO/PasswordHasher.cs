using System;
using System.Security.Cryptography;
using System.Text;

namespace JaegerSoft
{
    public static class PasswordHasher
    {
        /// <summary>
        /// Genera el hash SHA-256 en hexadecimal minúsculas (64 caracteres) usando codificación UTF-8.
        /// Compatible con SQL Server:
        /// LOWER(CONVERT(VARCHAR(64), HASHBYTES('SHA2_256', CAST(Contraseña AS VARCHAR(MAX))), 2))
        /// </summary>
        public static string Hash(string plainText)
        {
            if (plainText == null)
                plainText = string.Empty;

            using (var sha256 = SHA256.Create())
            {
                byte[] inputBytes = Encoding.UTF8.GetBytes(plainText);
                byte[] hashBytes = sha256.ComputeHash(inputBytes);

                var sb = new StringBuilder(hashBytes.Length * 2);
                foreach (byte b in hashBytes)
                    sb.Append(b.ToString("x2"));

                return sb.ToString();
            }
        }

        /// <summary>
        /// Compara la contraseña ingresada contra el hash almacenado usando comparación en tiempo constante.
        /// </summary>
        public static bool Verify(string plainText, string storedHash)
        {
            if (string.IsNullOrEmpty(storedHash))
                return false;

            string computedHash = Hash(plainText);
            return FixedTimeEquals(computedHash, storedHash.Trim().ToLowerInvariant());
        }

        private static bool FixedTimeEquals(string a, string b)
        {
            if (a.Length != b.Length)
                return false;

            int diff = 0;
            for (int i = 0; i < a.Length; i++)
                diff |= a[i] ^ b[i];

            return diff == 0;
        }
    }
}
