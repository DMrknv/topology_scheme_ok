using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace RemBuro.Services
{
    // Offline training identity, not a replacement for server-side authentication.
    public static class Session
    {
        public const string Email = "desk@remburo.test";
        static readonly byte[] Entropy = Encoding.UTF8.GetBytes("RemBuro/Desktop/session-v1");
        public static bool Verify(string email, string password)
        {
            if (!string.Equals(email?.Trim(), Email, StringComparison.OrdinalIgnoreCase) || password == null || password.Length > 128) return false;
            using (var k = new Rfc2898DeriveBytes(password, Encoding.UTF8.GetBytes("RemBuro.demo.001"), 100000, HashAlgorithmName.SHA256)) {
                var expected = Convert.FromBase64String("0cJqfuayX6Z0tfTB2yin1GxCGZxjtWCfM+xS3zCiCFU="); var got = k.GetBytes(expected.Length);
                int diff = 0; for (int i = 0; i < got.Length; i++) diff |= got[i] ^ expected[i]; return diff == 0;
            }
        }
        static string FileAt(string dir) { return Path.Combine(dir, "session.bin"); }
        public static bool Remembered(string dir)
        {
            if (!File.Exists(FileAt(dir))) return false;
            try {
                var data = ProtectedData.Unprotect(File.ReadAllBytes(FileAt(dir)), Entropy, DataProtectionScope.CurrentUser);
                return data.Length == 8 && BitConverter.ToInt64(data, 0) > DateTime.UtcNow.Ticks;
            } catch (CryptographicException) { return false; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; }
        }
        public static void Set(string dir, bool remember)
        {
            if (!remember) { if (File.Exists(FileAt(dir))) File.Delete(FileAt(dir)); return; }
            Directory.CreateDirectory(dir); File.WriteAllBytes(FileAt(dir), ProtectedData.Protect(BitConverter.GetBytes(DateTime.UtcNow.AddHours(12).Ticks), Entropy, DataProtectionScope.CurrentUser));
        }
    }
}
