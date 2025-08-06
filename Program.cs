using Serilog;
using Microsoft.Extensions.Localization;
using Microsoft.AspNetCore.Localization;
using System.Globalization;
using System.Threading.RateLimiting;
using Asp.Versioning;
using Asp.Versioning.ApiExplorer;
using Microsoft.Extensions.Options;
using Swashbuckle.AspNetCore.SwaggerGen;
using Microsoft.OpenApi.Models;
using System.Reflection;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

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
    // زبان‌های پشتیبانی شده برای سمت کلاینت و محتوا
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
    options.RejectionStatusCode = 429; // Too Many Requests
});
// ------------------- API Versioning -------------------
// اضافه کردن سرويس‌هاي ورژن‌بندي API
builder.Services.AddApiVersioning(options =>
{
    options.DefaultApiVersion = new ApiVersion(1, 0); // ورژن پيش‌فرض: 1.0
    options.AssumeDefaultVersionWhenUnspecified = true; // اگر ورژن مشخص نشد، از ورژن پيش‌فرض استفاده کن
    options.ReportApiVersions = true; // ورژن‌هاي پشتيباني شده را در هدر پاسخ اعلام کن

    // نحوه خواندن ورژن از درخواست. مثلاً از مسیر فراخوانی اکشن
    options.ApiVersionReader = new UrlSegmentApiVersionReader();
    // يا اگر مي‌خواهيم از هدر استفاده کنيد
    // options.ApiVersionReader = new HeaderApiVersionReader("api-version");
    // يا از Query String
    // options.ApiVersionReader = new QueryStringApiVersionReader("api-version");
})
.AddApiExplorer(options => // براي ادغام با Swagger
{
    // فرمت نام گروه براي Swagger UI (مثلاً "v1")
    options.GroupNameFormat = "'v'VVV";
    // جايگزيني پارامتر ورژن در مسير URL
    options.SubstituteApiVersionInUrl = true;
});
// ------------------- Services -------------------
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

// اين خط بايد بعد از AddApiExplorer باشد
builder.Services.AddSwaggerGen();

// پيکربندي (سواگر) براي پشتيباني از ورژن‌بندي
builder.Services.ConfigureOptions<ConfigureSwaggerOptions>();


builder.Services.AddMemoryCache();
builder.Services.AddLogging();

// افزودن سرويس MessageProvider به عنوان Scoped
builder.Services.AddScoped<Resources.MessageProvider>(sp =>
{
    var factory = sp.GetRequiredService<IStringLocalizerFactory>();
    return new Resources.MessageProvider(factory);
});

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

// ------------------- پيکربندي احراز هويت با JWT -------------------

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    // اين بخش نحوه اعتبارسنجي توکن را مشخص مي‌کند
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = false, // صادرکننده توکن را بررسي نمي‌کنيم
        ValidateAudience = false, // مخاطب توکن را بررسي نمي‌کنيم
        ValidateLifetime = true, // بررسي زمان انقضاي توکن
        ValidateIssuerSigningKey = true, // بررسي امضاي توکن

        // کليد امضاي توکن که براي اعتبارسنجي استفاده مي‌شود
        IssuerSigningKey = new SymmetricSecurityKey(Services.SecureTokenService.JwtSigningKey),

        // کليد رمزنگاري توکن (جی‌دبلیوایی) که براي رمزگشايي استفاده مي‌شود
        TokenDecryptionKey = new SymmetricSecurityKey(Services.SecureTokenService.JwtEncryptionKey),

        // الگوريتم‌هاي رمزنگاري و امضاي مورد استفاده در توکن
        // اين الگوريتم‌ها بايد با آنچه در SecureTokenService براي ساخت توکن استفاده شده، مطابقت داشته باشد
        TokenDecryptionKeyResolver = (token, securityToken, kid, parameters) =>
        {
            var keys = new List<SecurityKey>();
            keys.Add(new SymmetricSecurityKey(Services.SecureTokenService.JwtEncryptionKey));
            return keys;
        }
    };
});

builder.Services.AddAuthorization();
// ------------------- Application -------------------
var app = builder.Build();

// فعال‌سازی Localization Middleware
// این خط باید قبل از هر Middleware دیگری که نیاز به اطلاعات زبان دارد، باشد.
app.UseRequestLocalization(localizationOptions);

// ------------------- Middleware -------------------
app.UseRateLimiter();

if (app.Environment.IsDevelopment())
{
    // فعال سازی (سواگر) برای تولید داکیومنتها در قالب جیسون
    app.UseSwagger();
    // فعال‌سازي (سواگر یو‌آی) براي نمایش داکیومنت ها و پشتيباني از ورژن‌هاي مختلف
    app.UseSwaggerUI(options =>
    {
        var apiVersionDescriptionProvider = app.Services.GetRequiredService<IApiVersionDescriptionProvider>();
        foreach (var description in apiVersionDescriptionProvider.ApiVersionDescriptions)
        {
            options.SwaggerEndpoint($"/swagger/{description.GroupName}/swagger.json",
                description.GroupName.ToUpperInvariant());
        }
    });
}

// توجه توجه توجه: اگر خط زیر کامنت شود برنامه می‌تواند بدون (اچ‌تی‌تی‌پی‌اس) هم کــــار کند
// اگر چه در این برنامه دیتاها رمزنگاری می‌شود، ولی با غیر فعال کردن خط زیر ریسکهای زیادی
// ایجاد خواهد شد. چون آی‌پی‌ها و هدرها و ... دیگر رمزنگاری نــخواهند شد و قابل شنود هستند
app.UseHttpsRedirection();

// پیکربندی احراز هویت
app.UseAuthentication(); 
app.UseAuthorization();
app.MapControllers();
app.Run();



// کلاس کمکي براي پيکربندي (سواگر) با ورژن‌بندي
public class ConfigureSwaggerOptions : IConfigureOptions<SwaggerGenOptions>
{
    private readonly IApiVersionDescriptionProvider _provider;

    public ConfigureSwaggerOptions(IApiVersionDescriptionProvider provider) => _provider = provider;

    public void Configure(SwaggerGenOptions options)
    {
        // اضافه کردن يک (سواگر داکیومنت) براي هر ورژن از برنامه
        foreach (var description in _provider.ApiVersionDescriptions)
        {
            options.SwaggerDoc(description.GroupName, CreateVersionInfo(description));
        }

        // دريافت نام فايل مستندات از اسمبلي اصلي برنامه
        var xmlFilename = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
        // ساخت مسير کامل فايل مستندات
        var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFilename);

        // بررسي وجود فايل و اضافه کردن آن به سواگر
        if (File.Exists(xmlPath))
        {
            options.IncludeXmlComments(xmlPath);
        }
        else
        {
            // يک لاگ هشدار در صورتی که فايل مستندات پيدا نشد
            Console.WriteLine($"Warning: XML documentation file not found at {xmlPath}");
        }
    }

    private OpenApiInfo CreateVersionInfo(ApiVersionDescription description)
    {
        var info = new OpenApiInfo()
        {
            Title = "Bilan API", // نام API
            Version = description.ApiVersion.ToString(),
            Description = "This is a standard API that can be used for developing various applications.", // توضيحات API
        };

        if (description.IsDeprecated)
        {
            info.Description += " This API version has been deprecated.";
        }

        return info;
    }
}
