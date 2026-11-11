using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using SegurAppApi.Data;
using SegurAppApi.Helpers;
using SegurAppApi.Services;
using Serilog;
using System.Text;
using System.Reflection;

var builder = WebApplication.CreateBuilder(args);

var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(port))
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

var loggerConfig = new LoggerConfiguration()
    .MinimumLevel.Information()
    .WriteTo.Console();

if (builder.Environment.IsDevelopment())
    loggerConfig = loggerConfig.WriteTo.File("logs/log-.txt", rollingInterval: RollingInterval.Day);

Log.Logger = loggerConfig.CreateLogger();
builder.Host.UseSerilog();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString) && !builder.Environment.IsDevelopment())
    throw new InvalidOperationException("ConnectionStrings:DefaultConnection debe configurarse en producción.");

if (!builder.Environment.IsDevelopment()
    && connectionString?.Contains("db.", StringComparison.OrdinalIgnoreCase) == true
    && connectionString.Contains(".supabase.co", StringComparison.OrdinalIgnoreCase)
    && !connectionString.Contains("pooler.supabase.com", StringComparison.OrdinalIgnoreCase))
{
    Log.Warning(
        "Usás el host directo db.*.supabase.co (solo IPv6). Render requiere el Session pooler (aws-0-REGION.pooler.supabase.com).");
}

builder.Services.AddDbContext<SegurAppDbContext>(options =>
    options.UseNpgsql(connectionString));

builder.Services.AddControllers();

builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IUserService, UserService>();

if (FirebaseCredentialHelper.TryLoad(builder.Configuration) is not null)
{
    builder.Services.AddSingleton<IFcmService, FcmService>();
    Log.Information("FCM habilitado.");
}
else
{
    builder.Services.AddSingleton<IFcmService, NoOpFcmService>();
    Log.Warning("FCM deshabilitado. Configurá Firebase:CredentialsJson o firebase-credentials.json.");
}

var jwtSection = builder.Configuration.GetSection("Jwt");
var jwtKey = jwtSection["Key"];
if (string.IsNullOrWhiteSpace(jwtKey) && !builder.Environment.IsDevelopment())
    throw new InvalidOperationException("Jwt:Key debe configurarse en producción.");

var key = Encoding.UTF8.GetBytes(jwtKey ?? "SegurApp_Dev_Secret_Key_Min32Chars!!");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSection["Issuer"],
            ValidAudience = jwtSection["Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(key)
        };
    });

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        var configuredOrigins = builder.Configuration["Cors:Origins"]?
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            ?? [];

        policy
            .SetIsOriginAllowed(origin =>
            {
                if (string.IsNullOrWhiteSpace(origin) || !Uri.TryCreate(origin, UriKind.Absolute, out var uri))
                    return false;

                if (uri.Scheme is not ("http" or "https"))
                    return false;

                if (uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
                    || uri.Host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase))
                    return true;

                if (uri.Host.EndsWith(".vercel.app", StringComparison.OrdinalIgnoreCase))
                    return true;

                return configuredOrigins.Contains(origin, StringComparer.OrdinalIgnoreCase);
            })
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "SegurApp API", Version = "v1" });
    var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (File.Exists(xmlPath))
        options.IncludeXmlComments(xmlPath);

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Ingresá el token JWT obtenido en /api/auth/login"
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            []
        }
    });
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseForwardedHeaders(new ForwardedHeadersOptions
    {
        ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
    });
}

app.UseCors("AllowFrontend");

var showSwagger = app.Environment.IsDevelopment()
    || builder.Configuration.GetValue("ShowSwagger", false);

if (showSwagger)
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "SegurApp API v1");
        options.RoutePrefix = string.Empty;
    });
}

if (app.Environment.IsDevelopment())
    app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers().RequireAuthorization();

var runMigrations = builder.Configuration.GetValue("RunMigrations", true);
if (runMigrations && !string.IsNullOrWhiteSpace(connectionString))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<SegurAppDbContext>();
    db.Database.Migrate();
    Log.Information("Migraciones de base de datos aplicadas.");
}

app.Run();
