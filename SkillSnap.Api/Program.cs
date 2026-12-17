using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using SkillSnap.Api.Data;
using SkillSnap.Api.Models;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// Register controllers
builder.Services.AddControllers();

// Register in-memory caching
builder.Services.AddMemoryCache();

// Register EF Core and SQLite
builder.Services.AddDbContext<SkillSnapContext>(options =>
    options.UseSqlite("Data Source=skillsnap.db"));

// Register ASP.NET Identity
builder.Services.AddIdentity<ApplicationUser, IdentityRole>()
    .AddEntityFrameworkStores<SkillSnapContext>();

// Configure JWT authentication
var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("JWT key is missing.");

var keyBytes = Convert.FromBase64String(jwtKey);

if (keyBytes.Length < 32)
{
    throw new InvalidOperationException(
        "JWT key must contain at least 32 bytes.");
}

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme =
        JwtBearerDefaults.AuthenticationScheme;

    options.DefaultChallengeScheme =
        JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,

        ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidAudience = builder.Configuration["Jwt:Audience"],

        IssuerSigningKey = new SymmetricSecurityKey(keyBytes),

        ClockSkew = TimeSpan.Zero
    };
});

// Register authorization
builder.Services.AddAuthorization();

// Configure CORS for the Blazor client
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowClient", policy =>
    {
        policy.WithOrigins(
                "http://localhost:5201",
                "https://localhost:7141",
                "http://localhost:5023")
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

// Register OpenAPI
builder.Services.AddOpenApi();

var app = builder.Build();

// Initialize application roles and optional administrator account.
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;

    var roleManager =
        services.GetRequiredService<RoleManager<IdentityRole>>();

    var userManager =
        services.GetRequiredService<UserManager<ApplicationUser>>();

    // Ensure standard roles exist.
    foreach (var role in new[] { "User", "Admin" })
    {
        if (!await roleManager.RoleExistsAsync(role))
        {
            var result = await roleManager.CreateAsync(
                new IdentityRole(role));

            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Could not create the {role} role: " +
                    string.Join(", ", result.Errors.Select(e => e.Description)));
            }
        }
    }

        // Create individual portfolios for existing accounts
    // that do not yet have a linked portfolio.
    var existingUsers = await userManager.Users
        .Where(user => user.PortfolioUserId == null)
        .ToListAsync();

    var dbContext = services.GetRequiredService<SkillSnapContext>();

    foreach (var existingUser in existingUsers)
    {
        var portfolio = new PortfolioUser
        {
            Name = existingUser.UserName
                ?? existingUser.Email
                ?? "My Portfolio",
            Bio = string.Empty,
            ProfileImageUrl = string.Empty
        };

        dbContext.PortfolioUsers.Add(portfolio);
        await dbContext.SaveChangesAsync();

        existingUser.PortfolioUserId = portfolio.Id;

        var updateResult = await userManager.UpdateAsync(existingUser);

        if (!updateResult.Succeeded)
        {
            throw new InvalidOperationException(
                "Could not link an existing account to its portfolio: " +
                string.Join(", ", updateResult.Errors.Select(e => e.Description)));
        }
    }
    
    // Optionally promote an explicitly configured account to Admin.
    var adminEmail = app.Configuration["Admin:Email"];

    if (!string.IsNullOrWhiteSpace(adminEmail))
    {
        var adminUser = await userManager.FindByEmailAsync(adminEmail);

        if (adminUser != null &&
            !await userManager.IsInRoleAsync(adminUser, "Admin"))
        {
            var result = await userManager.AddToRoleAsync(
                adminUser, "Admin");

            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    "Could not assign the Admin role: " +
                    string.Join(", ", result.Errors.Select(e => e.Description)));
            }
        }
    }
}

// Configure HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseCors("AllowClient");

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
