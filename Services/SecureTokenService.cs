using System.Text;
using System.Text.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Caching.Memory;
using Resources;

namespace Services
{
    /// <summary>
    /// این کلاس مسئول رمزگشایی داده لاگین و صدور توکن جی‌دبلیوتی رمزنگاری‌شده است
    /// <para>
    /// همچنین امکان رمزگشایی و بررسی امضای توکن جی‌دبلیوتی را فراهم می‌کند
    /// </para>
    /// </summary>
    public class SecureTokenService
    {
        #region variable definition
        /// <summary>
        /// کلید 36 بایتی برای امضاء توکن جی‌دبلیوتی که فقط سرور باید از آن آگاه باشد و برای کلاینت ارسال نمی‌شود
        /// </summary>
        public static readonly byte[] JwtSigningKey = Encoding.UTF8.GetBytes("XXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXX");
        /// <summary>
        /// کلید 32 بایتی برای رمزنگاری توکن جی‌دبلیوتی که فقط سرور باید از آن آگاه باشد و برای کلاینت ارسال نمی‌شود
        /// </summary>
        public static readonly byte[] JwtEncryptionKey = Encoding.UTF8.GetBytes("XXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXX");
        /// <summary>
        /// کلید عمومی (آر‌اس‌ای) که از بیرون توسط کلاینت اعلام شده است
        /// </summary>
        private readonly byte[] _rsaPublicKeyBase64;
        /// <summary>
        /// مدت زمان انقضای توکن جی‌دبلیوتی
        /// </summary>
        private readonly TimeSpan _jwtExpiration;

        private readonly IMemoryCache _cache;
        private readonly MessageProvider _messages;
        private readonly ILogger<SecureTokenService> _logger;
        private readonly IStringLocalizer _localizer;
        #endregion

        public SecureTokenService(ILogger<SecureTokenService> logger,
                                  IStringLocalizerFactory factory,
                                  MessageProvider message,
                                  IConfiguration config,
                                  IMemoryCache cache)
        {
            _cache = cache;
            _logger = logger;
            _messages = message;
            var assemblyName = System.Reflection.Assembly.GetExecutingAssembly().GetName().Name!;
            _localizer = factory.Create("SharedMessage", assemblyName);
            //
            var rsaKeyString = config["RsaPublicKey"];
            if (string.IsNullOrWhiteSpace(rsaKeyString))
                throw new Exception(_localizer["RsaPublicKeyNotFound"]);
            try
            {
                _rsaPublicKeyBase64 = Convert.FromBase64String(rsaKeyString);
            }
            catch (FormatException)
            {
                throw new Exception(_localizer["RsaPublicKeyInvalidFormat"]);
            }
            //
            if (SecureTokenService.JwtSigningKey.Length < 32)
                throw new Exception(_localizer["JwtSigningKeyLengthInvalid"]);
            //
            if (SecureTokenService.JwtEncryptionKey.Length != 32)
                throw new Exception(_localizer["JwtEncryptionKeyLengthInvalid"]);
            //
            var expirationStr = config["JwtSettings:Expiration"];
            if (string.IsNullOrWhiteSpace(expirationStr))
                throw new Exception(_localizer["JwtExpirationNotFound"]);

            if (!TimeSpan.TryParse(expirationStr, out _jwtExpiration))
                throw new Exception(_localizer["JwtExpirationInvalidFormat"]);
        }

        /// <summary>
        /// این متد یک کلید (ای‌ایی‌اس) قوی و تصادفی تولید می‌کند و آن را با کلید عمومی (آر‌اس‌ای) که از سمت کاربر ارسال شده رمزنگاری می‌نماید
        /// <para>این کلید (ای‌ایی‌اس) تا زمان ریستارت سرور برای همه کاربران یکسان و قابل استفاده میباشد</para>
        /// </summary>
        /// <param name="publicRsaBase64">کلید عمومی (آر‌اس‌ای) به صورت رشته بیس۶۴</param>
        /// <returns>کلید (ای‌ایی‌اس) رمزنگاری‌شده با (آر‌اس‌ای) در قالب بیس۶۴، یا پیام خطا در صورت بروز مشکل</returns>
        public Models.ResultModel<string> GenerateEncryptedAesKey()
        {
            try
            {
                _logger.LogInformation(_localizer["AesKeyGenerationRequested"]);

                byte[] aesKey;

                var Keyresult = Helpers.CacheHelper.GetFromCache<byte[]>(_cache, Constants.CacheKeys.AesKey, _logger, _localizer, _messages.Errors, _localizer["AesKeyRetrievedSuccessfully"]);

                // اگر کلید قبلاً در کش موجود است، استفاده کن
                if (Keyresult.Data != null)
                {
                    aesKey = Keyresult.Data;
                    _logger.LogInformation(_localizer["AesKeyAlreadyExists"]);
                }
                else
                {
                    // تولید کلید ۳۲ بایتی (ای‌ایی‌اس) ۲۵۶ بیت
                    using var aes = Aes.Create();
                    aes.KeySize = 256;
                    aes.GenerateKey();
                    aesKey = aes.Key;

                    // ذخیره در کش سرور که تا زمان ریستارت سرور برای همه کاربران قابل استفاده خواهد بود
                    _cache.Set(Constants.CacheKeys.AesKey, aesKey);

                    _logger.LogInformation(_localizer["NewAesKeyGenerated"]);
                }
                // با کمک خط زیر میتوانیم کلید تولید شده را به صورت رشته‌ای ببینیم
                //string resuPPPlt = Convert.ToBase64String(aesKey);

                // تبدیل کلید عمومی (آر‌اس‌ای) از بیس۶۴ به آرایه بایت و بارگذاری در (آر‌اس‌ای) ایجاد شده
                using var rsa = RSA.Create();
                rsa.ImportSubjectPublicKeyInfo(_rsaPublicKeyBase64, out _);

                // رمزنگاری کلید (ای‌ایی‌اس) با استفاده از کلید عمومی (آر‌اس‌ای) ورودی به تابع
                var encryptedKey = rsa.Encrypt(aesKey, RSAEncryptionPadding.OaepSHA256);

                // تبدیل کلید رمزنگاری‌شده به رشته بیس۶۴
                var resultBase64 = Convert.ToBase64String(encryptedKey);

                _logger.LogInformation(_localizer["AesKeyGenerationSucceeded"]);
                return Models.ResultModel<string>.Success(_messages.Successes.Success, resultBase64);
            }
            catch (Exception ex)
            {
                string methodName = nameof(GenerateEncryptedAesKey);
                _logger.LogError(ex, _localizer["UnexpectedErrorInMethod"], methodName, ex.Message);
                return Models.ResultModel<string>.Failure(_messages.Errors.UnknownError);
            }
        }

        /// <summary>
        /// اين متد ابتدا داده لاگين رمزنگاري‌شده با ای‌ایی‌اس را رمزگشايي مي‌کند. چون ممکن است اس‌اس‌ال نداشته باشیم، نام کاربری و پسورد را رمزنگاری شده گرفتیم
        /// <para>
        /// سپس در صورت صحت اطلاعات کاربر، يک توکن جی‌دبلیوتی با امضاي ديجيتال ايجاد مي‌کند و در نهايت آن را با جی‌دبلیوایی رمزنگاري کرده و باز مي‌گرداند
        /// </para>
        /// </summary>
        /// <param name="encryptedLoginData">رشته جیسون رمزنگاري‌شده (بیس_64) حاوي اطلاعات ورود شامل نام کاربری، رمز عبور و سریال دفتر مالی</param>
        /// <returns>در صورت موفقيت، توکن رمزنگاري و امضاء شده؛ در غير اين صورت پيام خطا به همراه کد</returns>
        public Models.ResultModel<string> DecryptLoginAndIssueJwt(string encryptedLoginData)
        {
            try
            {

                var Keyresult = Helpers.CacheHelper.GetFromCache<byte[]>(_cache, Constants.CacheKeys.AesKey, _logger, _localizer, _messages.Errors, _localizer["AesKeyRetrievedSuccessfully"]);

                if (Keyresult.Data == null)
                    return Models.ResultModel<string>.Failure(_messages.Errors.ServiceUnavailable);


                _logger.LogInformation(_localizer["DecryptingLoginData"]);

                // رمزگشایی داده ورودی که با (ای‌ایی‌اس) رمزنگاری شده است
                var decryptedJson = DecryptAes(encryptedLoginData, Keyresult.Data, _localizer);

                // تبدیل رشته جیسون به دیکشنری
                var credential = JsonSerializer.Deserialize<Models.User>(decryptedJson);

                if (credential == null)
                {
                    _logger.LogWarning(_localizer["LoginDataConversionFailed"]);
                    return Models.ResultModel<string>.Failure(_messages.Errors.AuthenticationFailed);
                }

                _logger.LogInformation(_localizer["LoginChecking"], credential.Name);

                // بررسی صحت نام کاربری و رمز عبور در دفتر مالی مورد نظر
                if (UserLogin(ref credential) == false)
                {
                    _logger.LogWarning(_localizer["LoginFailed2"], credential.Name);
                    return Models.ResultModel<string>.Failure(_messages.Errors.AuthenticationFailed);
                }

                // تعریف اطلاعات هویتی مربوط به کاربر برای در در توکن جی‌دبلیوتی
                var claims = new[]
                {
                    new Claim(JwtRegisteredClaimNames.Sub, credential.Name!),              // شناسه اصلی کاربر
                    new Claim(ClaimTypes.SerialNumber, credential.Serial.ToString()!),   // شناسه یکتا
                    new Claim(ClaimTypes.Name, credential.Name!),                          // نام کاربر
                    new Claim(ClaimTypes.Role, credential.Role??string.Empty),             // نقش کاربر
                    new Claim(JwtRegisteredClaimNames.Iat,                                 // زمان ایجاد
                            DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(),
                            ClaimValueTypes.Integer64)
                };

                // ساخت کلید امضای جی‌دبلیوتی جهت اعتبار سنجی توکن
                var signingKey = new SymmetricSecurityKey(SecureTokenService.JwtSigningKey);

                // ایجاد توکن جی‌دبلیوتی با امضا و زمان انقضا
                var tokenDescriptor = new SecurityTokenDescriptor
                {
                    // تخصیص کلییم‌ها به توکن جی‌دبلیوتی
                    Subject = new ClaimsIdentity(claims),

                    // تعیین زمان انقضای توکن جی‌دبلیوتی
                    Expires = DateTime.UtcNow.Add(_jwtExpiration),

                    // امضاء توکن جی‌دبلیوتی 
                    SigningCredentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256),

                    // رمزنگاری توکن جی‌دبلیوتی
                    EncryptingCredentials = new EncryptingCredentials(
                        new SymmetricSecurityKey(SecureTokenService.JwtEncryptionKey),
                        SecurityAlgorithms.Aes256KW,                   // الگوریتم کلید (Key Wrapping)
                        SecurityAlgorithms.Aes256CbcHmacSha512)        // الگوریتم رمزنگاری و امضا
                };

                var handler = new JwtSecurityTokenHandler();

                // ایجاد توکن
                var token = handler.CreateEncodedJwt(tokenDescriptor);

                // بازگرداندن توکن رمزنگاری‌شده در قالب استاندارد
                return Models.ResultModel<string>.Success(_messages.Successes.LoginSuccess, token);
            }
            catch (Exception ex)
            {
                string methodName = nameof(DecryptLoginAndIssueJwt);
                _logger.LogError(ex, _localizer["UnexpectedErrorInMethod"], methodName, ex.Message);
                return Models.ResultModel<string>.Failure(_messages.Errors.UnknownError);
            }
        }

        /// <summary>
        /// این متد توکن جی‌دبلیوتی رمزنگاری شده (جی‌دبلیوایی) را رمزگشایی کرده و امضای آن را بررسی می‌کند
        /// و در صورت معتبر بودن، اطلاعات هویتی کاربر را در قالب استاندارد (ریزالت مدل) برمی‌گرداند
        /// </summary>
        /// <param name="encryptedJwt">توکن جی‌دبلیوتی رمزنگاری شده</param>
        /// <returns>شیء (کلیم_پرینسیپل) در صورت معتبر بودن، در غیر این صورت خطا پرتاب می‌شود</returns>
        public Models.ResultModel<ClaimsPrincipal> DecryptAndValidateToken(string encryptedJwt)
        {
            try
            {
                var validationParams = new TokenValidationParameters
                {
                    ValidateIssuer = false,
                    ValidateAudience = false,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(SecureTokenService.JwtSigningKey),  // بررسی امضا
                    TokenDecryptionKey = new SymmetricSecurityKey(SecureTokenService.JwtEncryptionKey) // رمزگشایی JWE
                };

                // بررسی صحت امضا و زمان انقضای توکن
                var handler = new JwtSecurityTokenHandler();
                var principal = handler.ValidateToken(encryptedJwt, validationParams, out _);

                return Models.ResultModel<ClaimsPrincipal>.Success(_messages.Successes.Success, principal);
            }
            catch (SecurityTokenExpiredException ex)
            {
                _logger.LogWarning(ex, _localizer["TokenExpired"], ex.Message);
                return Models.ResultModel<ClaimsPrincipal>.Failure(_messages.Errors.InvalidToken);
            }
            catch (SecurityTokenException ex)
            {
                _logger.LogWarning(ex, _localizer["TokenInvalid"], ex.Message);
                return Models.ResultModel<ClaimsPrincipal>.Failure(_messages.Errors.InvalidToken);
            }
            catch (Exception ex)
            {
                string methodName = nameof(DecryptAndValidateToken);
                _logger.LogError(ex, _localizer["UnexpectedErrorInMethod"], methodName, ex.Message);
                return Models.ResultModel<ClaimsPrincipal>.Failure(_messages.Errors.UnknownError);
            }
        }

        /// <summary>
        /// رمزنگاری یک رشته با استفاده از الگوریتم AES
        /// </summary>
        /// <param name="plainText">متن ساده برای رمزنگاری</param>
        /// <param name="key">کلیدی که باید داده با آن رمزنگاری شود</param>
        /// <returns>رشته رمزنگاری‌شده به صورت بیس_64 که شامل مقدار_اولیه نیز هست</returns>
        public static string EncryptAes(string plainText, byte[] key)
        {
            var aes = Aes.Create(); // ایجاد شی AES
            aes.KeySize = 256; // تعیین اندازه کلید مورد انتظار
            aes.Key = key; // تنظیم کلید
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            aes.GenerateIV(); // تولید مقدار_اولیه تصادفی

            var encryptor = aes.CreateEncryptor(); // ایجاد شی رمزنگار
            var inputBytes = Encoding.UTF8.GetBytes(plainText); // تبدیل متن به بایت
            var encrypted = encryptor.TransformFinalBlock(inputBytes, 0, inputBytes.Length); // رمزنگاری

            // ترکیب مقدار_اولیه و متن رمزنگاری‌شده و تبدیل به بیس_64
            var result = aes.IV.Concat(encrypted).ToArray();
            return Convert.ToBase64String(result);
        }

        /// <summary>
        /// رمزگشایی یک رشته رمزنگاری‌شده با AES
        /// </summary>
        /// <param name="encryptedBase64">رشته رمزنگاری‌شده بیس_64 که شامل مقدار_اولیه نیز هست</param>
        /// <param name="key">کلیدی که باید داده با آن رمزگشایی شود</param>
        /// <param name="localizer">شي براي چندزباني کردن پيام‌ها</param>
        /// <returns>متن ساده رمزگشایی‌شده</returns>
        public static string DecryptAes(string encryptedBase64, byte[] key, IStringLocalizer localizer)
        {
            try
            {
                // تبدیل رشته به آرایه بایت
                var data = Convert.FromBase64String(encryptedBase64);

                // طول رشته حداقل باید 16 کاراکتر باشد تا بتوان کلید را از آن استخراج کرد
                // AES-256 uses an IV with a length of 16 bytes.
                // If the data length is less than 16 bytes + minimum ciphertext length, the format is invalid.
                if (data.Length < 16)
                {
                    throw new FormatException(localizer["EncryptedDataTooShort"]);
                }

                var iv = data.Take(16).ToArray(); // استخراج مقدار_اولیه از ابتدای آرایه
                var cipher = data.Skip(16).ToArray(); // استخراج داده رمزنگاری‌شده

                var aes = Aes.Create();
                aes.KeySize = 256; // تعیین اندازه کلید مورد انتظار
                aes.Key = key; // تنظیم کلید
                aes.IV = iv; // تنظیم مقدار_اولیه
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;

                var decryptor = aes.CreateDecryptor(); // ایجاد رمزگشا
                var plain = decryptor.TransformFinalBlock(cipher, 0, cipher.Length); // رمزگشایی نهایی
                return Encoding.UTF8.GetString(plain); // تبدیل بایت به رشته و بازگشت
            }
            catch (FormatException ex)
            {
                // خطا در تبديل بيس64 يا فرمت داده
                throw new CryptographicException(localizer["InvalidBase64OrMalformedData"], ex);
            }
            catch (CryptographicException ex)
            {
                // خطاهاي مربوط به رمزگشايي: مثلاً کليد اشتباه، مقدار_اوليه اشتباه، پدينگ نامعتبر
                throw new CryptographicException(localizer["DecryptionFailedCorruptedData"], ex);
            }
            catch (Exception ex)
            {
                // هر خطاي غيرمنتظره ديگر
                throw new CryptographicException(localizer["UnexpectedAesDecryptionError"], ex);
            }
        }

        /// <summary>
        /// این متد نام کاربری و رمز عبور کاربر را در دفتر مالی تعیین شده بررسی میکند
        /// </summary>
        /// <param name="username">نام کاربری</param>
        /// <param name="password">رمز کاربر</param>
        /// <param name="officeSerial">سریال دفتر مالی مورد نظر کاربر</param>
        /// <returns>اگر نام گاربر و رمز عبور در دفتر مالی تعیین شده وجود داشته باشند، خروجی درست است در غیر این صورت خروجی متد غلط است</returns>
        private static bool UserLogin(ref Models.User credential)
        {
            // این متد لازم است بعدا نوشته شود
            if (credential.OfficeSerial == 1 && credential.Name == "Taherian" && credential.Password == "1234")
            {
                credential.Role = "Admin";
                credential.Serial = 1;
                return true;
            }
            else
            {
                credential.Role = string.Empty;
                credential.Serial = -1;
                return false;
            }
        }
    }
}
