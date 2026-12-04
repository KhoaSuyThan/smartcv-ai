using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DoAnCS.Services
{
    public interface IEncryptionService
    {
        // Mã hóa chuỗi văn bản sang chuẩn mới ENC2: (AES-256-CBC + IV ngẫu nhiên 16 byte)
        string Encrypt(string plainText);
        // Giải mã chuỗi văn bản (hỗ trợ cả ENC2: mới và ENC: cũ để tương thích ngược)
        string Decrypt(string cipherText);
    }

    public class EncryptionService : IEncryptionService
    {
        private readonly byte[] _key;
        private readonly byte[] _legacyKey;
        private readonly byte[] _legacyIv;
        private const string LegacyPrefix = "ENC:";
        private const string V2Prefix = "ENC2:";

        public EncryptionService(
            IConfiguration configuration,
            IHostEnvironment? environment = null,
            ILogger<EncryptionService>? logger = null)
        {
            // Khóa legacy chỉ dùng để giải mã tương thích ngược các API key cũ có tiền tố ENC:
            _legacyKey = GetFixedBytes("SmartCV_AI_SecretKey_2026_Secure", 32);
            _legacyIv = GetFixedBytes("SmartCV_Init_Vect", 16);

            string? configKey = configuration["Encryption:Key"];
            if (!string.IsNullOrWhiteSpace(configKey))
            {
                _key = DeriveKey32(configKey);
            }
            else if (environment == null || environment.IsDevelopment())
            {
                // Môi trường Development cho phép fallback khóa dev để không cản trở chạy local
                _key = _legacyKey;
            }
            else
            {
                // Môi trường Production thiếu Encryption:Key: cảnh báo đỏ và dùng file key ngẫu nhiên ngoài repo
                // để đảm bảo khởi động lại server vẫn giải mã được các khóa đã lưu trong CSDL.
                logger?.LogError("[SECURITY WARNING] Chưa cấu hình biến môi trường Encryption:Key ở Production! Hệ thống đang dùng khóa tự sinh cục bộ ngoài repo. Hãy thiết lập Encryption__Key càng sớm càng tốt.");
                _key = LoadOrCreateLocalKeyFile(configuration, logger);
            }
        }

        private static byte[] LoadOrCreateLocalKeyFile(IConfiguration configuration, ILogger<EncryptionService>? logger)
        {
            try
            {
                var uploadsFolder = configuration["StorageSettings:UploadsFolder"]
                                    ?? Path.Combine(Directory.GetCurrentDirectory(), "..", "DoAnWeb_Uploads");
                var keyDir = Path.Combine(uploadsFolder, ".keys");
                if (!Directory.Exists(keyDir)) Directory.CreateDirectory(keyDir);

                var keyFile = Path.Combine(keyDir, "smartcv_encryption.key");
                if (File.Exists(keyFile))
                {
                    var existing = File.ReadAllText(keyFile).Trim();
                    var decoded = Convert.FromBase64String(existing);
                    if (decoded.Length == 32) return decoded;
                }

                var generated = RandomNumberGenerator.GetBytes(32);
                File.WriteAllText(keyFile, Convert.ToBase64String(generated));
                return generated;
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "[SECURITY WARNING] Không thể tạo/đọc file khóa mã hóa cục bộ, dùng fallback tạm thời.");
                return RandomNumberGenerator.GetBytes(32);
            }
        }

        private static byte[] DeriveKey32(string rawKey)
        {
            // Dùng SHA-256 băm khóa cấu hình để luôn thu đủ 32 byte đồng đều cho AES-256
            return SHA256.HashData(Encoding.UTF8.GetBytes(rawKey));
        }

        private static byte[] GetFixedBytes(string input, int length)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(input);
            byte[] result = new byte[length];
            Array.Copy(bytes, result, Math.Min(bytes.Length, length));
            return result;
        }

        public string Encrypt(string plainText)
        {
            if (string.IsNullOrWhiteSpace(plainText)) return plainText;
            if (plainText.StartsWith(V2Prefix, StringComparison.Ordinal) ||
                plainText.StartsWith(LegacyPrefix, StringComparison.Ordinal))
            {
                return plainText;
            }

            // Sinh IV ngẫu nhiên 16 byte cho mỗi lần mã hóa chống lộ mẫu dữ liệu
            byte[] iv = RandomNumberGenerator.GetBytes(16);

            using Aes aes = Aes.Create();
            aes.Key = _key;
            aes.IV = iv;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;

            using var ms = new MemoryStream();
            ms.Write(iv, 0, iv.Length);

            using (var cs = new CryptoStream(ms, aes.CreateEncryptor(), CryptoStreamMode.Write))
            using (var sw = new StreamWriter(cs, Encoding.UTF8))
            {
                sw.Write(plainText);
            }

            return V2Prefix + Convert.ToBase64String(ms.ToArray());
        }

        public string Decrypt(string cipherText)
        {
            if (string.IsNullOrWhiteSpace(cipherText)) return cipherText;

            if (cipherText.StartsWith(V2Prefix, StringComparison.Ordinal))
            {
                try
                {
                    byte[] payload = Convert.FromBase64String(cipherText.Substring(V2Prefix.Length));
                    if (payload.Length <= 16) return cipherText;

                    byte[] iv = new byte[16];
                    Buffer.BlockCopy(payload, 0, iv, 0, 16);
                    int cipherLen = payload.Length - 16;

                    using Aes aes = Aes.Create();
                    aes.Key = _key;
                    aes.IV = iv;
                    aes.Mode = CipherMode.CBC;
                    aes.Padding = PaddingMode.PKCS7;

                    using var ms = new MemoryStream(payload, 16, cipherLen);
                    using var cs = new CryptoStream(ms, aes.CreateDecryptor(), CryptoStreamMode.Read);
                    using var sr = new StreamReader(cs, Encoding.UTF8);
                    return sr.ReadToEnd();
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[EncryptionError] Không thể giải mã API Key (ENC2): {ex.Message}");
                    return cipherText;
                }
            }

            // Tương thích ngược giải mã các bản ghi ENC: cũ
            if (cipherText.StartsWith(LegacyPrefix, StringComparison.Ordinal))
            {
                string encryptedData = cipherText.Substring(LegacyPrefix.Length);
                try
                {
                    byte[] buffer = Convert.FromBase64String(encryptedData);
                    using Aes aes = Aes.Create();
                    aes.Key = _legacyKey;
                    aes.IV = _legacyIv;

                    using var ms = new MemoryStream(buffer);
                    using var cs = new CryptoStream(ms, aes.CreateDecryptor(), CryptoStreamMode.Read);
                    using var sr = new StreamReader(cs, Encoding.UTF8);
                    return sr.ReadToEnd();
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[EncryptionError] Không thể giải mã API Key (ENC): {ex.Message}");
                    return cipherText;
                }
            }

            return cipherText;
        }
    }
}
