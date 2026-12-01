using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using TrainSystem.Api.Data;
using TrainSystem.Api.Data.Import;
using TrainSystem.Api.Models;
using TrainSystem.Api.Repositories;
using TrainSystem.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// Connection String
string? configuredConnectionString =
    builder.Configuration.GetConnectionString("DefaultConnection");

if (string.IsNullOrWhiteSpace(configuredConnectionString))
{
    throw new InvalidOperationException(
        "Set ConnectionStrings:DefaultConnection to a SQL Server connection string. Use .NET User Secrets for local development.");
}

SqlConnectionStringBuilder sqlConnection =
    new SqlConnectionStringBuilder(configuredConnectionString);

if (string.IsNullOrWhiteSpace(sqlConnection.DataSource))
{
    throw new InvalidOperationException(
        "ConnectionStrings:DefaultConnection must specify a SQL Server host.");
}

if (string.IsNullOrWhiteSpace(sqlConnection.InitialCatalog))
{
    sqlConnection.InitialCatalog = "TrainSystemDb";
}

string connectionString = sqlConnection.ConnectionString;

// Controllers and Swagger
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "TrainSystem.Api",
        Version = "v1"
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter your JWT access token."
    });

    options.AddSecurityRequirement(document =>
        new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document)] = []
        });
});

// Database
builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    options.UseSqlServer(connectionString);
});

builder.Services.AddMemoryCache();
builder.Services.AddHttpClient<TrainStopLookupService>(client =>
{
    client.BaseAddress = new Uri("https://www.qetarmasr.com/");
    client.Timeout = TimeSpan.FromSeconds(8);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("EraaSoftTrainSchedules/1.0");
});

// Identity
builder.Services.AddIdentityCore<ApplicationUser>(options =>
{
    options.User.RequireUniqueEmail = true;
})
    .AddRoles<IdentityRole>()
    .AddSignInManager()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

// JWT Configuration
string? jwtSigningKey = builder.Configuration["Jwt:SigningKey"];

if (string.IsNullOrWhiteSpace(jwtSigningKey) ||
    Encoding.UTF8.GetByteCount(jwtSigningKey) < 32)
{
    throw new InvalidOperationException(
        "Set Jwt:SigningKey to a signing key of at least 32 bytes. Use .NET User Secrets for local development.");
}

var signingKey =
    new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSigningKey));

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],

            ValidateAudience = true,
            ValidAudience = builder.Configuration["Jwt:Audience"],

            ValidateIssuerSigningKey = true,
            IssuerSigningKey = signingKey,

            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],

            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero
        };
    });

builder.Services.AddAuthorization();

// Dependency Injection
builder.Services.AddScoped(
    typeof(IRepository<>),
    typeof(Repository<>));

builder.Services.AddScoped<IBookingService, BookingService>();

var app = builder.Build();

if (args.Contains("--import-train-data", StringComparer.OrdinalIgnoreCase))
{
    using IServiceScope scope = app.Services.CreateScope();
    ApplicationDbContext dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await dbContext.Database.MigrateAsync();

    string importRoot = Path.Combine(app.Environment.ContentRootPath, "Data", "Import");
    TrainDataImportResult result = await new TrainDataImporter(dbContext).ImportAsync(importRoot);
    Console.WriteLine($"Imported train data: {result.TotalStations} stations (+{result.NewStations}), " +
        $"{result.TotalTrains} trains (+{result.NewTrains}), " +
        $"{result.TotalScheduleTemplates} schedule templates (+{result.NewScheduleTemplates}), " +
        $"{result.TotalFares} fares (+{result.NewFares}). " +
        $"Skipped {result.SkippedAreaSummaryPrices} area-summary prices.");
    return;
}

// Swagger and Database Seeding
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();

    using (IServiceScope scope = app.Services.CreateScope())
    {
        ApplicationDbContext dbContext =
            scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        await dbContext.Database.MigrateAsync();

        await DbInitializer.SeedStationsAsync(dbContext);
        await DbInitializer.SeedCairoAlexandriaRouteAsync(dbContext);
        await DbInitializer.SeedTrainTypesAsync(dbContext);
        await DbInitializer.SeedTrainsAsync(dbContext);
        await DbInitializer.SeedJourneysAsync(dbContext);
        await DbInitializer.SeedFaresAsync(dbContext, app.Configuration, app.Logger);
    }
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
