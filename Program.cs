using Serilog;
using Microsoft.Extensions.Localization;
using Microsoft.AspNetCore.Localization;
using System.Globalization;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// ------------------- Logger -------------------
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    //.WriteTo.Console() // می‌تونید این خط رو فعال کنید تا لاگ‌ها در کنسول هم نمایش داده بشن
    .WriteTo.MSSqlServer(
        connectionString: builder.Configuration.GetConnectionString("DefaultConnection"),
        sinkOptions: new Serilog.Sinks.MSSqlServer.MSSqlServerSinkOptions
        {
            TableName = "APILogs",
            AutoCreateSqlTable = true
        })
    .CreateLogger();
builder.Host.UseSerilog();  // جایگزینی لاگر پیش ‌فرض

// ------------------- Localization -------------------
builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");

var supportedCultures = new[] { "en", "fa" };
var localizationOptions = new RequestLocalizationOptions
{
    // زبان پیش‌فرض برنامه
    DefaultRequestCulture = new RequestCulture("fa"),
    // زبان‌های پشتیبانی شده برای UI و محتوا
    SupportedCultures = supportedCultures.Select(c => new CultureInfo(c)).ToList(),
    SupportedUICultures = supportedCultures.Select(c => new CultureInfo(c)).ToList(),
    // ارائه‌دهندگان تشخیص زبان. ترتیب در اینجا اهمیت دارد!
    RequestCultureProviders = new List<IRequestCultureProvider>
    {
        // 1. اول از همه، سعی می‌کند زبان را از Query String (مثلاً ?culture=en) بخواند.
        new QueryStringRequestCultureProvider(),
        // 2. سپس سعی می‌کند زبان را از کوکی بخواند. این برای حفظ انتخاب زبان کاربر مفید است.
        new CookieRequestCultureProvider(),
        // 3. در نهایت، اگر در Query String یا کوکی پیدا نکرد، از هدر Accept-Language استفاده می‌کند.
        new AcceptLanguageHeaderRequestCultureProvider()
    }
};

// ------------------- RateLimiting -------------------
// خواندن تنظیمات RateLimitConfigs از IConfiguration به صورت داینامیک 
var rateLimitConfigsSection = builder.Configuration.GetSection("RateLimitConfigs");
var generalSection = builder.Configuration.GetSection("General");

builder.Services.AddRateLimiter(options =>
{
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
    {
        var endpoint = $"{httpContext.Request.Method}:{httpContext.Request.Path.Value?.ToLower()}";

        // پیدا کردن تنظیمات مرتبط با این endpoint از تنظیمات داینامیک
        var matchedConfig = rateLimitConfigsSection.GetChildren()
            .FirstOrDefault(section => string.Equals(section.GetValue<string>("Endpoint")?.ToLower(), endpoint, StringComparison.OrdinalIgnoreCase));

        // اگر تنظیمات خاص پیدا نشد، از جنرال استفاده کن
        var configSection = matchedConfig ?? generalSection;

        var permitLimit = configSection.GetValue<int>("PermitLimit");
        var windowStr = configSection.GetValue<string>("Window") ?? "00:01:00";
        var queueLimit = configSection.GetValue<int>("QueueLimit");
        var queueOrderStr = configSection.GetValue<string>("QueueProcessingOrder") ?? "OldestFirst";

        var queueOrder = queueOrderStr == "NewestFirst"
            ? QueueProcessingOrder.NewestFirst
            : QueueProcessingOrder.OldestFirst;

        return RateLimitPartition.GetFixedWindowLimiter(endpoint, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permitLimit,
            Window = TimeSpan.Parse(windowStr),
            QueueProcessingOrder = queueOrder,
            QueueLimit = queueLimit
        });
    });

    // کد وضعیت (اچ‌تی‌تی‌پی‌) برای رد درخواست بیش از حد
    options.RejectionStatusCode = 429;
});
// ------------------- Services -------------------
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddMemoryCache();
builder.Services.AddLogging();

// افزودن سرویس MessageProvider به عنوان Scoped
builder.Services.AddScoped<Resources.MessageProvider>();

// تنظیم سرویس SecureTokenService
builder.Services.AddScoped<Services.SecureTokenService>(sp =>
{
    var logger = sp.GetRequiredService<ILogger<Services.SecureTokenService>>();
    var factory = sp.GetRequiredService<IStringLocalizerFactory>();
    var message = sp.GetRequiredService<Resources.MessageProvider>();
    var config = sp.GetRequiredService<IConfiguration>();
    var cache = sp.GetRequiredService<Microsoft.Extensions.Caching.Memory.IMemoryCache>();
    return new Services.SecureTokenService(logger, factory, message, config, cache);
});

// ------------------- Application -------------------
var app = builder.Build();

// فعال‌سازی Localization Middleware
// این خط باید قبل از هر Middleware دیگری که نیاز به اطلاعات زبان دارد، باشد.
app.UseRequestLocalization(localizationOptions);

// ------------------- Middleware -------------------
app.UseRateLimiter();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// توجه توجه توجه: اگر خط زیر کامنت شود برنامه می‌تواند بدون (اچ‌تی‌تی‌پی‌اس) هم کــــار کند
// اگر چه در این برنامه دیتاها رمزنگاری می‌شود، ولی با غیر فعال کردن خط زیر ریسکهای زیادی
// ایجاد خواهد شد. چون آی‌پی‌ها و هدرها و ... دیگر رمزنگاری نــخواهند شد و قابل شنود هستند
app.UseHttpsRedirection();

app.UseAuthorization();
app.MapControllers();
app.Run();