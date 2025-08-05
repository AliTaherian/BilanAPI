using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using Resources;
using Services;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;

namespace Controllers.v1
{
    /// <summary>
    /// Authentication controller responsible for handling login and encrypted token validation
    /// </summary>
    [ApiController]
    [Authorize] // این کنترلر به طور پیش‌فرض نیاز به احراز هویت دارد
    [ApiVersion("1.0")] // اعلام پشتيباني از ورژن 1.0
    [Route("api/v{version:apiVersion}/[controller]")] // تغيير مسير براي شامل شدن ورژن
    public class AuthController : ControllerBase
    {
        #region  variable Definition
        private readonly MessageProvider _messages;
        private readonly SecureTokenService _service;
        private readonly ILogger<AuthController> _logger;
        private readonly IStringLocalizer _localizer;
        #endregion

        #region  Constructors
        /// <summary>
        /// Controller Constructors
        /// </summary>
        /// <param name="service">Secure Token Management Service</param>
        public AuthController(SecureTokenService service, ILogger<AuthController> logger, MessageProvider message, IStringLocalizerFactory factory)
        {
            _service = service;
            _logger = logger;
            _messages = message;
            var assemblyName = System.Reflection.Assembly.GetExecutingAssembly().GetName().Name!;
            _localizer = factory.Create("SharedMessage", assemblyName);
        }
        #endregion

        #region Controlleres
        /// <summary>
        /// Generates an AES key and returns it encrypted using the server's RSA public key.
        /// </summary>
        /// <returns>A Base64-encoded string containing the AES key encrypted with the server's RSA public key.</returns>
        [HttpPost("getaeskey")]
        [AllowAnonymous] // این خط (نیاز به احراز هویت) روی کلاس را برای اکشن زیر نادیده می‌گیرد
        public IActionResult GenerateEncryptedAesKey()
        {
            // وظیفه این اکشن تولید کلید (ای‌ایی‌اس) و بازگرداندن رشته بیس۶۴
            //     حاوی کلید (ای‌ایی‌اس) رمزنگاری‌شده با (آر‌اس‌ای) سرور می‌باشد

            _logger.LogInformation(_localizer["AesKeyGenerationRequestReceived"]);

            var result = _service.GenerateEncryptedAesKey();

            if (result.Code != _messages.Successes.Success.Code)
            {
                _logger.LogWarning(_localizer["AesKeyGenerationFailed"], result.Message);
                return BadRequest(result);
            }

            _logger.LogInformation(_localizer["GeneratedAesKeyHasBeenSent"]);
            return Ok(result);
        }

        /// <summary>
        /// Receives encrypted login data, performs authentication, and issues a JWE (JSON Web Encryption) token upon success.
        /// </summary>
        /// <param name="encryptedLogin">A string containing an encrypted JSON object representing a user instance.</param>
        /// <returns>
        /// On success, returns an encrypted JWT (JWE); otherwise, returns an error response with appropriate status code and message.
        /// </returns>
        [HttpPost("login")]
        [AllowAnonymous] // این خط (نیاز به احراز هویت) روی کلاس را برای اکشن زیر نادیده می‌گیرد
        public async Task<IActionResult> Login([FromBody] string encryptedLogin)
        {
            // وظیفه این اکشن دریافت رشته رمزنگــــــــــاری‌شده جیسون شامل نمونه‌ای از کلاس کاربر می‌باشد
            // سپس احــــــراز هویت و صدور توکن جی‌دبلیوتی رمزنگاری‌شده (جی‌دبلیو‌ایی) انجام می‌شود.در صورت
            // موفقيت توکن رمزنگاری‌شده، در غير اين صورت پاسخ خطا با کد و پيام مناسب برگردانده خواهد شد

            _logger.LogInformation(_localizer["LoginRequestReceived"]);
            var tokenResult = _service.DecryptLoginAndIssueJwt(encryptedLogin);

            if (tokenResult.Code != _messages.Successes.LoginSuccess.Code)
            {
                _logger.LogWarning(_localizer["LoginFailed"], tokenResult.Message);

                // دو ثانیه تأخیر برای کاهش سرعت حمله احتمالی هکرها
                // اگر از ترد استفاده کنیم، منابع سرور سریع پر می‌شود
                //                  برای همین از تسک استفاده شده است
                await Task.Delay(2000);

                var failureResult = Models.ResultModel<string>.Failure(_messages.Errors.AuthenticationFailed);
                return Unauthorized(failureResult);
            }

            _logger.LogInformation(_localizer["LoginSucceeded"]);

            var successResult = Models.ResultModel<string>.Success(_messages.Successes.Success, tokenResult.Data!);
            return Ok(successResult);
        }

        /// <summary>
        /// Designed for client-side use to manually validate an encrypted JWT (JWE) by querying the server.  
        /// Verifies the token's integrity and expiration, and returns the associated user identity if valid.
        /// </summary>
        /// <param name="encryptedJwt">A signed and encrypted JWT (JSON Web Token) string.</param>
        /// <returns>
        /// If the token is valid, returns the user's identity information along with a success status;  
        /// otherwise, returns an appropriate error message.
        /// </returns>
        [HttpPost("verify")]
        [Authorize(Roles = "Admin")] // دسترسی برای نقش مدیر
        public async Task<IActionResult> Verify([FromBody] string encryptedJwt)
        {
            // این اکشن برای کلایـــنت طراحی شده است تا بتواند به صورت دستـــی و در صورت نیاز
            // رشته توکن (جی‌دبلیوتی) رمزنگاری و امضاء شده را برای سرور ارسال کند و اعتبـــار
            // توکن (صحت توکن و اعتبار زمانی) را از سرور استعـــــلام کند. در صورت معتبر بودن
            // توکن، اطلاعات هویتی کاربر به همراه اعلام موفقيت را از سرور دریافت نماید. همچنین
            //                          در صورت نامعتبر بودن، پيام خطای مناسب برگردانده می‌شود

            _logger.LogInformation(_localizer["TokenValidationRequest"]);

            var validationResult = _service.DecryptAndValidateToken(encryptedJwt);

            if (validationResult.Code != _messages.Successes.Success.Code)
            {
                _logger.LogWarning(_localizer["TokenInvalidOrExpired"], validationResult.Message);

                if (validationResult.Code == _messages.Errors.InvalidToken.Code)
                    return Unauthorized(Models.ResultModel<string>.Failure(_messages.Errors.InvalidToken));

                return BadRequest(Models.ResultModel<string>.Failure(_messages.Errors.UnknownError));
            }

            var principal = validationResult.Data!;
            var userInfo = new
            {
                Serial = principal.FindFirst(ClaimTypes.SerialNumber)?.Value ?? string.Empty,
                Name = principal.Identity?.Name ?? string.Empty,
                Role = principal.FindFirst(ClaimTypes.Role)?.Value ?? string.Empty
            };

            _logger.LogInformation(_localizer["TokenValid"], userInfo.Name);

            return Ok(Models.ResultModel<object>.Success(_messages.Successes.Success, userInfo));
        }

        /// <summary>
        /// Demonstrates a sample implementation of a custom controller method in the application.
        /// <para>This method is marked as virtual, allowing it to be overridden in version 2.</para>
        /// </summary>
        /// <param name="Parameter">Sample input parameter</param>
        /// <returns>A standardized response object</returns>
        [Authorize(Roles = "Admin, User")] // دسترسی برای هر دو نقش
        [HttpPost("DoSomething")]
        public virtual IActionResult DoSomething([FromBody] string Parameter)
        {
            // این اکشن نمونه مثالی از پیاده سازی اکشن‌های سفــــــارشی برنامه می‌باشد
            // این اکشن به صورت ویرچوال نوشته شده. یعنی میتواند در ورژن دو باز نویسی
            //                                 شود. همچنین خروجی آن استاندارد می‌باشد
            //
            //
            //
            // بررسی کنید که کاربر احراز هویت شده باشد
            // این بررسی اضافی و غیرضروری است. چون اگر احراز هویت نشده باشد اصلا وارد این متد نمی‌شود
            // ولی شرط زیر رو اینجا گذاشتم تا یادم بمونه این کار رو هم می‌شه کرد
            if (!User.Identity?.IsAuthenticated ?? false)
            {
                return Unauthorized(Models.ResultModel<string>.Failure(_messages.Errors.AuthenticationFailed));
            }

            // دریافت نقش کاربر
            var userRole = User.FindFirst(ClaimTypes.Role)?.Value;

            // این شرط هم هیچ‌گاه اتفاق نمی‌افتد. چون حتما کاربر نقش داشته
            if (string.IsNullOrEmpty(userRole))
            {
                return BadRequest(Models.ResultModel<string>.Failure(_messages.Errors.AuthorizationFailed));
            }

            // اگر نیاز به بررسی نقش‌ها و کنترل سطح دسترسی باشد به روش زیر عمل می‌کنیم
            if (User.IsInRole("Admin"))
            {
                _logger.LogInformation(_localizer["AdminAccessGranted"], User.Identity!.Name);
                return Ok(Models.ResultModel<string>.Success(_messages.Successes.Success, $"{_localizer["HelloAdmin"]}: {userRole}. {_localizer["AccessGranted"]}"));
            }
            else if (User.IsInRole("User") && User.HasClaim("Permission", "CanViewReports"))
            {
                _logger.LogInformation(_localizer["UserAccessGrantedWithPermission"], User.Identity!.Name);
                return Ok(Models.ResultModel<string>.Success(_messages.Successes.Success, $"{_localizer["WelcomeUser"]}: {userRole}. {_localizer["AccessGranted"]}"));
            }
            else
            {
                _logger.LogWarning(_localizer["AuthorizationFailedForUser"], User.Identity!.Name, userRole);

                // اگر نقش کاربر، یکی از نقشهای تعیین شده در بالای متد نباشد، نرم افزارهای میانی به طور
                // خودکار پاسخ مناسب را برمی‌گردانند و درخواست هرگز به این اکشن جاری وارد نمی‌شود. پس در
                // اینجا کاربر احراز هویت شده است اما مجوز کافی ندارد. یعنی نقش "کاربر" دارد ولی دسترسی
                //                                                                          لازم را ندارد
                var failureResult = Models.ResultModel<string>.Failure(_messages.Errors.AuthorizationFailed);
                return StatusCode(403, failureResult); // برگرداندن 403 Forbidden با بدنه ResultModel

            }
        }

        #endregion
    }
}
