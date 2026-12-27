using ElPrado.Data;
using ElPrado.Data.Interfaces;
using ElPrado.DataFactory;
using ElPrado.DataFactory.Factories;
using ElPrado.DataFactory.Interfaces;
using ElPrado.Reports.Interfaces;
using ElPrado.Reports.Services;
using ElPrado.Services;
using ElPrado.Services.Agents;
using ElPrado.Services.Interfaces;
using ElPrado.Services.Services;
using ElPrado.WebApi;
using ElPrado.WebApi.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Serilog;
using System.Reflection;
using System.Text;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// Usar el archivo de configuración según el entorno
var configBuilder = new ConfigurationBuilder()
    .SetBasePath(Directory.GetCurrentDirectory())
    .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
    .AddJsonFile($"appsettings.{Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Production"}.json", optional: true)
    .AddEnvironmentVariables()
    .Build();

builder.WebHost.UseConfiguration(configBuilder);
if (!builder.Environment.IsDevelopment())
{
    builder.WebHost.UseUrls("http://*:80");
}

// Configurar Serilog
builder.Host.UseSerilog((ctx, lc) => lc.ReadFrom.Configuration(ctx.Configuration));

// Add services
builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
     {
         options.JsonSerializerOptions.Converters.Add(
             new JsonStringEnumConverter());
     });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.AddSecurityDefinition("bearerAuth", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "JWT Authorization header using the Bearer scheme."
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "bearerAuth" }
            },
            new string[] {}
        }
    });
});

// CORS dinámico según el entorno
var policyName = "CorsPolicy";
var allowedOrigins =
    builder.Configuration.GetSection("AllowedOrigins").Get<string[]>() ??
    Array.Empty<string>();

if (builder.Environment.IsDevelopment())
{
    builder.Services.AddCors(options =>
    {
        options.AddPolicy(policyName, policy =>
        {
            policy
                .WithOrigins(allowedOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod();
        });
    });
}
else
{
    builder.Services.AddCors(options =>
    {
        options.AddPolicy(policyName, policy =>
        {
            policy
                .SetIsOriginAllowed(origin =>
                {
                    if (string.IsNullOrEmpty(origin))
                        return false;

                    var host = new Uri(origin).Host;

                    return allowedOrigins.Any(x =>
                        host.Equals(x, StringComparison.OrdinalIgnoreCase) ||
                        host.EndsWith("." + x, StringComparison.OrdinalIgnoreCase));
                })
                .AllowAnyHeader()
                .AllowAnyMethod();
        });
    });
}

JwtOptions jwtOptions = JwtOptions.FromConfiguration(configBuilder);
builder.Services.AddSingleton(jwtOptions);
builder.Services.AddSingleton<WebJwtTokenIssuer>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters()
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidAudience = jwtOptions.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtOptions.Key)
            ),
            ClockSkew = TimeSpan.Zero
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("Cliente", policy => policy.RequireRole("Cliente"));
    options.AddPolicy("UsuarioInterno", policy => policy.RequireRole("UsuarioInterno"));
    options.AddPolicy("Autogestion", policy => policy.RequireRole("Cliente", "UsuarioInterno"));
    options.DefaultPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});


// Connection factory para Firebird
builder.Services.AddSingleton<IDbConnectionFactory, FirebirdConnectionFactory>();

// Repositorios creados con factory
builder.Services.AddSingleton<IConfigServicesRepository, ConfigServicesRepository>();
builder.Services.AddSingleton<IXmlRepository, FirebirdXmlRepository>(); //Data Protection

// Data Protection
builder.Services.AddDataProtection()
    .SetApplicationName("ElPradoCRM");

// Configuración correcta (sin BuildServiceProvider)
builder.Services.AddSingleton<IConfigureOptions<KeyManagementOptions>>(sp =>
    new ConfigureOptions<KeyManagementOptions>(options =>
    {
        options.XmlRepository = sp.GetRequiredService<IXmlRepository>();
    }));


builder.Services.AddMemoryCache(); // registra IMemoryCache exigido por ReportImageService

// Configuraciones fuertemente tipadas
builder.Services.Configure<ElPrado.Core.Configuration.PdfSettings>(builder.Configuration.GetSection("PdfSettings"));
builder.Services.Configure<ElPrado.Core.Configuration.ImagenSettings>(builder.Configuration.GetSection("ImagenSettings"));
builder.Services.Configure<ElPrado.Core.Configuration.FrontendSettings>(builder.Configuration.GetSection("FrontendSettings"));

// DI
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
builder.Services.AddScoped<IUserContextService, UserContextService>();
builder.Services.AddScoped<IRecuperacionClaveEmailService, RecuperacionClaveEmailService>();
builder.Services.AddScoped<IPdfStorageService, PdfStorageService>();
builder.Services.AddScoped<IPdfService, PdfService>();
builder.Services.AddScoped<IImageStorageService, LocalImageStorageService>();
builder.Services.AddScoped<IReportImageService, ReportImageService>();
builder.Services.AddHttpClient<IAfipWsfeGateway, AfipWsfeGateway>(client =>
{
    string baseUrl = builder.Configuration["AfipWebApi:BaseUrl"] ?? "http://localhost:5000";
    client.BaseAddress = new Uri(baseUrl);
    client.Timeout = TimeSpan.FromSeconds(60);
});

// Configuraciones varias
ElPrado.Reports.Configuration.DocSettings.Configurar();

// Registrar los servicios IA
builder.Services.AddHttpClient<GeminiAgente>();
builder.Services.AddHttpClient<OpenAIAgente>();

// Registrar una "Fábrica" o selector simple
builder.Services.AddTransient<Func<string, IAgenteIA>>(serviceProvider => key =>
{
    return key switch
    {
        "Gemini" => serviceProvider.GetRequiredService<GeminiAgente>(),
        "OpenAI" => serviceProvider.GetRequiredService<OpenAIAgente>(),
        _ => throw new NotImplementedException()
    };
});


var app = builder.Build();

// Middleware global de errores
app.UseMiddleware<ElPrado.WebApi.MiddleWares.ErrorHandlingMiddleware>();

// Swagger solo en dev/staging
if (app.Environment.IsDevelopment() || app.Environment.IsStaging())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseHttpsRedirection(); // Forzar HTTPS en producción
}

app.UseCors(policyName);

app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new ElPrado.Dto.Dtos.ApiResponse<object>
{
    Data = new
    {
        Service = "ElPrado.WebApi",
        Status = "available",
        Version = Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? Assembly.GetEntryAssembly()?.GetName().Version?.ToString()
            ?? "unknown"
    }
})).AllowAnonymous();

app.MapControllers();

app.Run();
