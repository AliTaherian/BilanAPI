using System.Text;

namespace Systems
{
    /// <summary>
    /// کلاس سرویس خدماتی
    /// </summary>
    public class ATNCommon
    {
        #region static variable definition
        /// <summary>
        /// کلید 36 بایتی برای امضاء توکن جی‌دبلیوتی
        /// </summary>
        internal static byte[] jwtSigningKey = Encoding.UTF8.GetBytes("XXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXX");
        /// <summary>
        /// کلید 32 بایتی برای رمزنگاری توکن جی‌دبلیوتی
        /// </summary>
        internal static byte[] jwtEncryptionKey = Encoding.UTF8.GetBytes("XXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXX");
        /// <summary>
        /// کلید 32 بایتی برای رمزنگاری بدنه داده 
        /// </summary>
        internal static byte[] AesKey = Encoding.UTF8.GetBytes("XXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXX");
        /// <summary>
        /// مدت زمان اعتبار توکن جی‌دبلیوتی بر حسب ساعت 
        /// </summary>
        internal static int ExpirationHours = 1;
        /// <summary>
        /// مدت زمان اعتبار توکن جی‌دبلیوتی بر حسب دقیقه 
        /// </summary>
        internal static int ExpirationMinutes = 20;
        /// <summary>
        /// مدت زمان اعتبار توکن جی‌دبلیوتی بر حسب ثانیه 
        /// </summary>
        internal static int ExpirationSeconds = 30;
        #endregion

        #region none static variable definition
        public Models.Errors Errors { get; }
        public Models.Successes Successes { get; }
        #endregion

        /// <summary>
        /// سازنده استاتیک که فقط یک بار و فقط در یکی از شرایط ذیل اجرا می‌شود
        /// <para>اولین عضو استاتیک این کلاس (تابع یا متغیر) مورد دسترسی قرار بگیرد</para>
        /// <para>یا یک نمونه (اینستنس) از این کلاس ساخته شود</para>
        /// </summary>
        static ATNCommon()
        {
            if (jwtSigningKey.Length < 32)
                throw new Exception("jwtSigningKey باید حداقل ۳۲ بایت باشد");
            if (jwtEncryptionKey.Length != 32)
                throw new Exception("jwtEncryptionKey باید دقیقا ۳۲ بایت باشد");
            if (AesKey.Length != 32)
                throw new Exception("AesKey باید دقیقا ۳۲ بایت باشند");
        }

        /// <summary>
        /// سازنده غیر استاتیک که در هنگام ساخت هر نمونه (اینستنس) از این کلاس با توجه به سیگنیچر، فراخوانی می‌شود
        /// <para>همچنین این سازنده فقط در (چند زبانگی) استفاده می‌شود</para>
        /// </summary>
        public ATNCommon(Microsoft.Extensions.Localization.IStringLocalizer<Resources.SharedMessage> localizer)
        {
            Errors = new Models.Errors(localizer);
            Successes = new Models.Successes(localizer);
        }

    }
}
