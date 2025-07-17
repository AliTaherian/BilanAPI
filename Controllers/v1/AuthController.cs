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
    /// کنترلر احراز هویت که عملیات لاگین و بررسی توکن رمزنگاری‌شده را انجام می‌دهد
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
        /// سازنده کنترلر
        /// </summary>
        /// <param name="service">سرویس مدیریت توکن‌های امن</param>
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
        /// تولید کلید (ای‌ایی‌اس) و بازگرداندن آن به صورت رمزنگاری‌شده با (آر‌اس‌ای) سرور
        /// </summary>
        /// <returns>رشته بیس۶۴ حاوی کلید (ای‌ایی‌اس) رمزنگاری‌شده با (آر‌اس‌ای) سرور</returns>
        [HttpPost("getaeskey")]
        [AllowAnonymous] // این خط (نیاز به احراز هویت) روی کلاس را برای اکشن زیر نادیده می‌گیرد
        public IActionResult GenerateEncryptedAesKey()
        {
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
        /// دریافت داده لاگین رمزنگاری‌شده، احراز هویت و صدور توکن جی‌دبلیوتی رمزنگاری‌شده (JWE)
        /// </summary>
        /// <param name="encryptedLogin">رشته رمزنگاری‌شده جیسون شامل نمونه ای از کلاس کاربر می‌باشد</param>
        /// <returns>در صورت موفقيت توکن رمزنگاری‌شده، در غير اين صورت پاسخ خطا با کد و پيام مناسب</returns>
        [HttpPost("login")]
        [AllowAnonymous] // این خط (نیاز به احراز هویت) روی کلاس را برای اکشن زیر نادیده می‌گیرد
        public async Task<IActionResult> Login([FromBody] string encryptedLogin)
        {
            _logger.LogInformation(_localizer["LoginRequestReceived"]);
            var tokenResult = _service.DecryptLoginAndIssueJwt(encryptedLogin);

            if (tokenResult.Code != _messages.Successes.LoginSuccess.Code)
            {
                _logger.LogWarning(_localizer["LoginFailed"], tokenResult.Message);

                // دو ثانیه تأخیر برای کاهش سرعت حمله احتمالی هکرها
                await Task.Delay(2000);

                var failureResult = Models.ResultModel<string>.Failure(_messages.Errors.AuthenticationFailed);
                return Unauthorized(failureResult);
            }

            _logger.LogInformation(_localizer["LoginSucceeded"]);

            var successResult = Models.ResultModel<string>.Success(_messages.Successes.Success, tokenResult.Data!);
            return Ok(successResult);
        }

        /// <summary>
        /// این اکشن برای کلاینت طراحی شده است تا بتواند به صورت دستی و در صورت نیاز، اعتبار یک توکن (جی‌دبلیوتی) رمزنگاری‌شده را از سرور استعلام کند (بررسی صحت و اعتبار زمانی) و اطلاعات کاربر را دریافت نماید
        /// </summary>
        /// <param name="encryptedJwt">رشته توکن (جی‌دبلیوتی)، رمزنگاری و امضاء شده</param>
        /// <returns>در صورت معتبر بودن توکن، اطلاعات هویتی کاربر به همراه اعلام موفقيت، در غير اين صورت پيام خطا برگردانده می‌شود</returns>
        [HttpPost("verify")]
        public IActionResult Verify([FromBody] string encryptedJwt)
        {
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
                Serial = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? string.Empty,
                Name = principal.Identity?.Name ?? string.Empty,
                Role = principal.FindFirst(ClaimTypes.Role)?.Value ?? string.Empty
            };

            _logger.LogInformation(_localizer["TokenValid"], userInfo.Name);

            return Ok(Models.ResultModel<object>.Success(_messages.Successes.Success, userInfo));
        }

        /// <summary>
        /// این متد نمونه مثالی از پیاده سازی کنترلرهای سفارشی برنامه می‌باشد
        /// <para>این متد به صورت ویرچوال نوشته شده. یعنی میتواند در ورژن دو باز نویسی شود</para>
        /// </summary>
        /// <param name="encryptedJwt"></param>
        /// <returns>خروجی استاندارد</returns>
        [Authorize(Roles = "Admin, User")] // دسترسی برای هر دو نقش
        [HttpPost("DoSomething")]
        public virtual IActionResult DoSomething([FromBody] string Parameter)
        {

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
