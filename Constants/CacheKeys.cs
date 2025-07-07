namespace Constants
{
    /// <summary>
    /// کلیدهای ثابت مورد استفاده در حافظه کش
    /// برای دسترسی یکنواخت و جلوگیری از اشتباه تایپی
    /// </summary>
    public static class CacheKeys
    {
        /// <summary>
        /// کلیدموقت مربوط به (ای‌ایی‌اس) تولید شده برای هر کاربر
        /// </summary>
        public const string AesKey = "AesKey";

        /// <summary>
        /// کلید عمومی RSA ثبت ‌شده برای کاربر
        /// </summary>
        public const string PublicRsaKey = "PublicRsaKey";

        /// <summary>
        /// کلید ذخیره‌سازی توکن (جی‌دبلیوتی) موقت
        /// </summary>
        public const string JwtToken = "JwtToken";

        /// <summary>
        /// کلید ذخیره‌سازی اطلاعات هویتی کاربر (Claims) پس از ورود موفق
        /// </summary>
        public const string UserPrincipal = "UserPrincipal";

    }
}
