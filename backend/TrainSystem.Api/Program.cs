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
using System.Globalization;
using Microsoft.AspNetCore.Localization;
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
builder.Services.AddLocalization(options =>options.ResourcesPath = "Resources"); 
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

const string defaultCulture = "en";

CultureInfo[] supportedCultures =
[
    new CultureInfo("en"),
    new CultureInfo("ar")
];

builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    options.DefaultRequestCulture = new RequestCulture(defaultCulture);
    options.SupportedCultures = supportedCultures;
    options.SupportedUICultures = supportedCultures;
});

// Dependency Injection
builder.Services.AddScoped(
    typeof(IRepository<>),
    typeof(Repository<>));

builder.Services.AddScoped<IBookingService, BookingService>();

var app = builder.Build();

var localizationOptions = app.Services
    .GetRequiredService<
        Microsoft.Extensions.Options.IOptions<RequestLocalizationOptions>>()
    .Value;

app.UseRequestLocalization(localizationOptions);
// Import Railway Data
if (args.Contains("--import-train-data", StringComparer.OrdinalIgnoreCase))
{
    using IServiceScope scope = app.Services.CreateScope();

    ApplicationDbContext dbContext =
        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

    await dbContext.Database.MigrateAsync();

    string importRoot = Path.Combine(
        app.Environment.ContentRootPath, "Data", "Import");

    TrainDataImportResult result =
        await new TrainDataImporter(dbContext).ImportAsync(importRoot);

    Console.WriteLine(
        $"Imported train data: {result.TotalStations} stations (+{result.NewStations}), " +
        $"{result.TotalTrains} trains (+{result.NewTrains}), " +
        $"{result.TotalScheduleTemplates} schedule templates (+{result.NewScheduleTemplates}), " +
        $"{result.TotalFares} fares (+{result.NewFares}). " +
        $"Skipped {result.SkippedAreaSummaryPrices} area-summary prices.");

    return;
}

// Initialize Demonstration Data and Accounts
if (args.Contains("--seed-demo-data", StringComparer.OrdinalIgnoreCase))
{
    using IServiceScope scope = app.Services.CreateScope();

    ApplicationDbContext dbContext =
        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

    UserManager<ApplicationUser> userManager =
        scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

    await dbContext.Database.MigrateAsync();

    await DbInitializer.SeedAsync(
        dbContext, app.Configuration, app.Logger);

    int cairoId = StationNames.Index(
        await dbContext.Stations.ToListAsync())["Cairo"].Id;

    var accounts = new[]
    {
        (
            Role: "Admin",
            Email: "admin@example.com",
            Name: "Administrator",
            PasswordKey: "Demo:AdminPassword",
            StationId: (int?)null
        ),
        (
            Role: "Passenger",
            Email: "passenger@example.com",
            Name: "Passenger",
            PasswordKey: "Demo:PassengerPassword",
            StationId: (int?)null
        ),
        (
            Role: "StationOfficer",
            Email: "officer@example.com",
            Name: "Station Officer",
            PasswordKey: "Demo:OfficerPassword",
            StationId: (int?)cairoId
        )
    };

    await using var transaction =
        await dbContext.Database.BeginTransactionAsync();

    foreach (var account in accounts)
    {
        ApplicationUser? existingUser =
            await userManager.FindByEmailAsync(account.Email);

        if (existingUser != null)
        {
            if (!await userManager.IsInRoleAsync(existingUser, account.Role))
            {
                throw new InvalidOperationException(
                    $"Unexpected role for {account.Email}.");
            }

            Console.WriteLine(
                $"Account already exists: {account.Email}");

            continue;
        }

        string password =
            app.Configuration[account.PasswordKey]
            ?? throw new InvalidOperationException(
                $"Missing {account.PasswordKey}.");

        var user = new ApplicationUser
        {
            FullName = account.Name,
            Email = account.Email,
            UserName = account.Email,
            EmailConfirmed = true,
            StationId = account.StationId
        };

        IdentityResult result =
            await userManager.CreateAsync(user, password);

        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                string.Join(", ",
                    result.Errors.Select(error => error.Description)));
        }

        result = await userManager.AddToRoleAsync(user, account.Role);

        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                string.Join(", ",
                    result.Errors.Select(error => error.Description)));
        }

        Console.WriteLine(
            $"Created {account.Role}: {account.Email}");
    }

    await transaction.CommitAsync();

    Console.WriteLine("Demonstration data initialized successfully.");

    return;
}

// Swagger and Development Database Seeding
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();

    using (IServiceScope scope = app.Services.CreateScope())
    {
        ApplicationDbContext dbContext =
            scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        await dbContext.Database.MigrateAsync();

        await DbInitializer.SeedAsync(
            dbContext, app.Configuration, app.Logger);
    }   
}

// React Frontend
app.UseDefaultFiles();
app.UseStaticFiles();

// Authentication and Authorization
app.UseAuthentication();
app.UseAuthorization();

// API Endpoints
app.MapControllers();

// Unmatched API Requests
app.MapFallback("/api/{**path}", () => Results.NotFound());

// React Client-Side Routing
app.MapFallbackToFile("index.html");

app.Run();