using Microsoft.Extensions.Localization;

namespace Models
{
    /// <summary>
    /// دسته‌بندی وضعیت‌های پاسخ ای‌پی‌آی برای تحلیل، مستندسازی و کنترل بهتر
    /// </summary>
    public enum ResultCategory
    {
        #region Values
        /// <summary>
        /// عملیات با موفقیت انجام شده است
        /// </summary>
        Success,

        /// <summary>
        /// خطاهایی که ناشی از درخواست نادرست از سمت کاربر هستند
        /// </summary>
        ClientError,

        /// <summary>
        /// برای هر چیزی که مربوط به توکن، هویت‌سنجی یا مجوز دسترسی است
        /// </summary>
        Unauthorized,

        /// <summary>
        /// برای خطاهایی که به دلیل اعتبارسنجی ورودی ایجاد شده‌اند
        /// </summary>
        ValidationError,

        /// <summary>
        /// زمانی که داده‌ای مورد انتظار در سیستم یافت نمی‌شود
        /// </summary>
        NotFound,

        /// <summary>
        /// در صورت وجود تضاد یا تکرار در داده (مثلاً درج رکورد تکراری)
        /// </summary>
        Conflict,

        /// <summary>
        /// خطاهایی که به دلیل مشکلات داخلی سرور یا پایگاه داده رخ می‌دهند
        /// </summary>
        ServerError,

        /// <summary>
        /// زمانی که تعداد درخواست‌های کاربر از حد مجاز بیشتر باشد (حفاظت از سیستم)
        /// </summary>
        RateLimit,

        /// <summary>
        /// زمانی که سرویس موقتاً قادر به پاسخ‌گویی نیست
        /// </summary>
        ServiceUnavailable,

        /// <summary>
        /// سایر خطاهای ناشناخته که در دسته‌بندی‌های دیگر نمی‌گنجند
        /// </summary>
        Unknown
        #endregion
    }

    /// <summary>
    /// مدل استاندارد برای پاسخ به درخواست‌های ای‌پی‌آی
    /// </summary>
    /// <typeparam name="T">نوع داده‌ای که در پاسخ قرار می‌گیرد</typeparam>
    public class ResultModel<T>
    {
        #region  variable Definition
        /// <summary>
        /// کد وضعیت پاسخ
        /// </summary>
        public int Code { get; set; }

        /// <summary>
        /// پیام توضیحی
        /// </summary>
        public string? Message { get; set; }

        /// <summary>
        /// داده بازگشتی از درخواست - در صورت نیاز
        /// </summary>
        public T? Data { get; set; }
        #endregion

        #region  Constructors
        /// <summary>
        /// سازنده کمکی برای موفقیت
        /// </summary>
        internal static ResultModel<T> Success(ResultCode success, T data)
            => new() { Code = success.Code, Message = success.Message, Data = data };

        /// <summary>
        /// سازنده کمکی برای خطا
        /// </summary>
        internal static ResultModel<T> Failure(ResultCode error)
            => new() { Code = error.Code, Message = error.Message, Data = default };
        #endregion
    }

    /// <summary>
    /// نماینده یک کد (خطا یا موفقیت) به همراه پیام پیش‌فرض آن
    /// </summary>
    public sealed class ResultCode
    {
        #region  variable Definition
        public int Code { get; }

        public string Message { get; }

        public ResultCategory Category { get; }
        #endregion

        #region  Constructors
        public ResultCode(int code, string message, ResultCategory category)
        {
            Code = code;
            Message = message;
            Category = category;
        }
        #endregion
    }

    /// <summary>
    /// کلاس کاربر
    /// </summary>
    public class User
    {
        #region  variable Definition
        /// <summary>
        /// سریال کاربر
        /// </summary>
        public int? Serial { get; set; }

        /// <summary>
        /// کد کاربر
        /// </summary>
        public int? Code { get; set; }

        /// <summary>
        /// نام کاربر
        /// </summary>
        public string? Name { get; set; }

        /// <summary>
        /// رمز ورود کاربر
        /// </summary>
        public string? Password { get; set; }

        /// <summary>
        /// نقش کاربر
        /// </summary>
        public string? Role { get; set; }

        /// <summary>
        /// سریال دفتر مالی یا شرکت
        /// </summary>
        public int? OfficeSerial { get; set; }
        #endregion
    }

}
