using Serilog;

var builder = WebApplication.CreateBuilder(args);

// ------------------- Logger -------------------
// اضافه کردن لاگر قبل از ساخت اپلیکیشن
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    //.WriteTo.Console() // همچنان نمایش در کنسول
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

builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    var supportedCultures = new[] { "fa", "en" };
    options.SetDefaultCulture("fa"); // زبان پیش‌فرض
    options.AddSupportedCultures(supportedCultures);
    options.AddSupportedUICultures(supportedCultures);
});
// ------------------- Services -------------------
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddMemoryCache();

builder.Services.AddScoped<Resources.MessageProvider>();
builder.Services.AddScoped<Services.SecureTokenService>(sp =>
{
    var logger = sp.GetRequiredService<ILogger<Services.SecureTokenService>>();
    var localizer = sp.GetRequiredService<Microsoft.Extensions.Localization.IStringLocalizer<Resources.SharedMessage>>();
    var message = sp.GetRequiredService<Resources.MessageProvider>();
    var config = sp.GetRequiredService<IConfiguration>();
    var cache = sp.GetRequiredService<Microsoft.Extensions.Caching.Memory.IMemoryCache>();
    return new Services.SecureTokenService(logger, localizer, message, config, cache);
});
// ------------------- Application -------------------
var app = builder.Build();

// ------------------- Middleware -------------------
// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseRequestLocalization(); // باید قبل از کنترلرها باشه

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
