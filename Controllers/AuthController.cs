using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using Resources;
using Services;
using Asp.Versioning;

namespace Controllers
{
    /// <summary>
    /// کنترلر احراز هویت که عملیات لاگین و بررسی توکن رمزنگاری‌شده را انجام می‌دهد
    /// </summary>
    [ApiController]
    // اعلام پشتيباني از ورژن 1.0
    [ApiVersion("1.0")]
    // تغيير مسير براي شامل شدن ورژن
    [Route("api/v{version:apiVersion}/[controller]")]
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
        /// دریافت توکن رمزنگاری‌شده، بررسی صحت و اعتبار زمانی و بازگرداندن اطلاعات کاربر
        /// </summary>
        /// <param name="encryptedJwt">رشته توکن جی‌دبلیوتی، رمزنگاری و امضاء شده</param>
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
        #endregion
    }
}
