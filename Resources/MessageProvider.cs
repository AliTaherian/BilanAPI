using Microsoft.Extensions.Localization;
using Models;

namespace Resources
{
    /// <summary>
    /// لیست خطاهای رایج در ای‌پی‌آی
    /// </summary>
    public class Errors
    {
        #region  variable Definition

        /// <summary>
        /// خطای ناشناخته رخ داده است
        /// </summary>
        public ResultCode UnknownError => new(1000, _localizer["UnknownError"], ResultCategory.Unknown);

        /// <summary>
        /// توکن نامعتبر یا منقضی شده است
        /// </summary>
        public ResultCode InvalidToken => new(1001, _localizer["InvalidToken"], ResultCategory.Unauthorized);

        /// <summary>
        /// نام کاربری یا رمز عبور نادرست است
        /// </summary>
        public ResultCode AuthenticationFailed => new(1002, _localizer["AuthenticationFailed"], ResultCategory.Unauthorized);

        /// <summary>
        /// شما مجوز دسترسی به این بخش را ندارید
        /// </summary>
        public ResultCode AuthorizationFailed => new(1003, _localizer["AuthorizationFailed"], ResultCategory.Unauthorized);

        /// <summary>
        /// ورودی نامعتبر است
        /// </summary>
        public ResultCode ValidationError => new(1004, _localizer["ValidationError"], ResultCategory.ValidationError);

        /// <summary>
        /// داده‌ای یافت نشد
        /// </summary>
        public ResultCode DataNotFound => new(1005, _localizer["DataNotFound"], ResultCategory.NotFound);

        /// <summary>
        /// داده تکراری است
        /// </summary>
        public ResultCode DuplicateData => new(1006, _localizer["DuplicateData"], ResultCategory.Conflict);

        /// <summary>
        /// خطا در ارتباط با پایگاه داده
        /// </summary>
        public ResultCode DatabaseError => new(1007, _localizer["DatabaseError"], ResultCategory.ServerError);

        /// <summary>
        /// مقدار ورودی صحیح نیست
        /// </summary>
        public ResultCode InvalidInput => new(1008, _localizer["InvalidInput"], ResultCategory.ValidationError);

        /// <summary>
        /// تعداد درخواست بیش از حد مجاز است
        /// </summary>
        public ResultCode RateLimitExceeded => new(1009, _localizer["RateLimitExceeded"], ResultCategory.RateLimit);

        /// <summary>
        /// سرویس موقتاً در دسترس نیست
        /// </summary>
        public ResultCode ServiceUnavailable => new(1010, _localizer["ServiceUnavailable"], ResultCategory.ServiceUnavailable);

        private readonly IStringLocalizer _localizer;
        #endregion

        #region  Constructors
        public Errors(IStringLocalizer localizer)
        {
            _localizer = localizer;
        }
        #endregion
    }

    /// <summary>
    /// لیست موفقیت‌های رایج در ای‌پی‌آی
    /// </summary>
    public class Successes
    {
        #region  variable Definition
        /// <summary>
        /// عملیات با موفقیت انجام شد
        /// </summary>
        public ResultCode Success => new(0, _localizer["Success"], ResultCategory.Success);

        /// <summary>
        /// رکورد با موفقیت ایجاد شد
        /// </summary>
        public ResultCode Created => new(2001, _localizer["Created"], ResultCategory.Success);

        /// <summary>
        /// رکورد با موفقیت به‌روزرسانی شد
        /// </summary>
        public ResultCode Updated => new(2002, _localizer["Updated"], ResultCategory.Success);

        /// <summary>
        /// رکورد با موفقیت حذف شد
        /// </summary>
        public ResultCode Deleted => new(2003, _localizer["Deleted"], ResultCategory.Success);

        /// <summary>
        /// ورود با موفقیت انجام شد
        /// </summary>
        public ResultCode LoginSuccess => new(2004, _localizer["LoginSuccess"], ResultCategory.Success);

        private readonly IStringLocalizer _localizer;
        #endregion

        #region  Constructors
        public Successes(IStringLocalizer localizer)
        {
            _localizer = localizer;
        }
        #endregion
    }

    public class MessageProvider
    {
        public Errors Errors { get; }
        public Successes Successes { get; }

        private readonly IStringLocalizer _localizer;

        public MessageProvider(IStringLocalizerFactory factory)
        {
            var assemblyName = System.Reflection.Assembly.GetExecutingAssembly().GetName().Name!;
            _localizer = factory.Create("SharedMessage", assemblyName);
            Errors = new Errors(_localizer);
            Successes = new Successes(_localizer);
        }
    }
}
