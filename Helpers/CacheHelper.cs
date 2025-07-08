using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Models;

namespace Helpers
{
    /// <summary>
    /// کلاس کمکی برای عملیات مرتبط با کش (Cache)
    /// </summary>
    public static class CacheHelper
    {
        /// <summary>
        /// بازیابی مقدار از کش به همراه بررسی وجود و اعتبار آن
        /// </summary>
        /// <typeparam name="T">نوع داده‌ای که انتظار داریم</typeparam>
        /// <param name="cache">شی IMemoryCache فعلی</param>
        /// <param name="key">کلید ذخیره‌شده در کش</param>
        /// <param name="logger">شی لاگر برای ثبت هشدارها و خطاها</param>
        /// <param name="localizer">شی برای چندزبانی کردن پیام‌ها</param>
        /// <param name="errors">لیست خطاهای پروژه برای استفاده در پاسخ‌ها</param>
        /// <param name="successMessage">پیام موفقیت هنگام یافتن مقدار کش شده</param>
        /// <returns>نتیجه استاندارد شامل داده یا خطا</returns>
        public static ResultModel<T> GetFromCache<T>(
            IMemoryCache cache,
            string key,
            ILogger logger,
            IStringLocalizer localizer,
            Resources.Errors errors,
            string successMessage)
        {
            if (!cache.TryGetValue(key, out T? value) || value == null)
            {
                logger.LogWarning(localizer["KeyNotFoundOrExpired"], key);
                return ResultModel<T>.Failure(errors.ServiceUnavailable);
            }

            return ResultModel<T>.Success(new ResultCode(0, successMessage, ResultCategory.Success), value);
        }
    }
}
