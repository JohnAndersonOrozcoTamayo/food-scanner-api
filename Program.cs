using Microsoft.EntityFrameworkCore;
using FoodScannerAPI.Data;
using FoodScannerAPI.Services;
using FoodScannerAPI.Middleware;
using System.Text.Json.Serialization;
using System.Security.Claims;

var builder = WebApplication.CreateBuilder(args);

// Configurar JSON serializer globalmente para Minimal API
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = null;
    options.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
});

// Configuración optimizada para 256 MB RAM
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 10 * 1024 * 1024; // 10 MB
    options.Limits.MaxConcurrentConnections = 100;
    options.Limits.MaxConcurrentUpgradedConnections = 100;
});

// Servicios
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = null;
        options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "Food Scanner API", Version = "v1" });
    c.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme",
        Name = "Authorization",
        In = Microsoft.OpenApi.Models.ParameterLocation.Header,
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });
    c.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference
                {
                    Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

// Database
var connectionString = builder.Configuration.GetConnectionString("PostgreSQL") 
    ?? throw new InvalidOperationException("PostgreSQL connection string not configured");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(connectionString, npgsqlOptions =>
    {
        npgsqlOptions.EnableRetryOnFailure(
            maxRetryCount: 3,
            maxRetryDelay: TimeSpan.FromSeconds(5),
            errorCodesToAdd: null);
    }));

// Servicios personalizados
builder.Services.AddSingleton<IOcrService, OcrService>();
builder.Services.AddHttpClient<IGrokService, GrokService>();

// CORS
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

var app = builder.Build();

// Migraciones automáticas
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    try
    {
        if (db.Database.CanConnect())
        {
            db.Database.Migrate();
        }
        else
        {
            var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
            logger.LogWarning("Cannot connect to database. Migrations will be skipped. Make sure PostgreSQL is running or configure a valid connection string.");
        }
    }
    catch (Exception ex)
    {
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
        logger.LogWarning(ex, "Error applying migrations. The application will continue but database operations may fail.");
    }
}

// Middleware
app.UseJwtMiddleware();
app.UseCors();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseAuthorization();

// Endpoints
app.MapPost("/api/scan", async (
    HttpContext context,
    IOcrService ocrService,
    ApplicationDbContext db) =>
{
    if (!context.User.Identity?.IsAuthenticated ?? true)
    {
        return Results.Unauthorized();
    }

    var userId = context.User.FindFirst("sub")?.Value 
        ?? context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value 
        ?? throw new UnauthorizedAccessException("User ID not found in token");

    if (!context.Request.HasFormContentType)
    {
        return Results.BadRequest(new { error = "Content-Type must be multipart/form-data" });
    }

    var form = await context.Request.ReadFormAsync();
    var file = form.Files["image"];

    if (file == null || file.Length == 0)
    {
        return Results.BadRequest(new { error = "Image file is required" });
    }

    if (file.Length > 10 * 1024 * 1024) // 10 MB
    {
        return Results.BadRequest(new { error = "Image file too large (max 10 MB)" });
    }

    try
    {
        var extractedText = await ocrService.ExtractTextAsync(file.OpenReadStream());

        var scanResult = new FoodScannerAPI.Models.ScanResult
        {
            UserId = userId,
            ExtractedText = extractedText,
            CreatedAt = DateTime.UtcNow
        };

        db.ScanResults.Add(scanResult);
        await db.SaveChangesAsync();

        return Results.Ok(new FoodScannerAPI.DTOs.ScanResponseDto
        {
            ExtractedText = extractedText,
            ScanId = scanResult.Id.ToString()
        });
    }
    catch (Exception ex)
    {
        var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Error processing scan");
        return Results.Problem("Error processing image", statusCode: 500);
    }
})
.WithName("ScanImage")
.WithTags("Scan")
.Produces<FoodScannerAPI.DTOs.ScanResponseDto>()
.Produces(401)
.Produces(400);

app.MapPost("/api/analyze", async (
    HttpContext context,
    FoodScannerAPI.DTOs.AnalyzeRequestDto request,
    IGrokService grokService,
    ApplicationDbContext db) =>
{
    if (!context.User.Identity?.IsAuthenticated ?? true)
    {
        return Results.Unauthorized();
    }

    var userId = context.User.FindFirst("sub")?.Value 
        ?? context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value 
        ?? throw new UnauthorizedAccessException("User ID not found in token");

    if (string.IsNullOrWhiteSpace(request.Text))
    {
        return Results.BadRequest(new { error = "Text is required" });
    }

    try
    {
        // Obtener restricciones del usuario
        var profile = await db.UserProfiles
            .FirstOrDefaultAsync(p => p.UserId == userId);
        
        var restrictions = profile?.Restrictions ?? new List<string>();

        var analysis = await grokService.AnalyzeTextAsync(request.Text, restrictions);

        // Guardar análisis si hay scanId
        if (!string.IsNullOrEmpty(request.ScanId) && int.TryParse(request.ScanId, out var scanId))
        {
            var scanResult = await db.ScanResults.FindAsync(scanId);
            if (scanResult != null && scanResult.UserId == userId)
            {
                scanResult.AnalysisResult = System.Text.Json.JsonSerializer.Serialize(analysis);
                await db.SaveChangesAsync();
            }
        }

        return Results.Ok(analysis);
    }
    catch (Exception ex)
    {
        var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Error analyzing text");
        return Results.Problem("Error analyzing text", statusCode: 500);
    }
})
.WithName("AnalyzeText")
.WithTags("Analyze")
.Accepts<FoodScannerAPI.DTOs.AnalyzeRequestDto>("application/json")
.Produces<FoodScannerAPI.DTOs.AnalyzeResponseDto>()
.Produces(401)
.Produces(400);

app.MapGet("/api/history/{userId}", async (
    string userId,
    HttpContext context,
    ApplicationDbContext db) =>
{
    if (!context.User.Identity?.IsAuthenticated ?? true)
    {
        return Results.Unauthorized();
    }

    var currentUserId = context.User.FindFirst("sub")?.Value 
        ?? context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

    // Solo puede ver su propio historial
    if (currentUserId != userId)
    {
        return Results.Forbid();
    }

    var history = await db.ScanResults
        .Where(s => s.UserId == userId)
        .OrderByDescending(s => s.CreatedAt)
        .Take(50)
        .Select(s => new FoodScannerAPI.DTOs.HistoryResponseDto
        {
            Id = s.Id,
            ExtractedText = s.ExtractedText,
            AnalysisResult = s.AnalysisResult,
            CreatedAt = s.CreatedAt
        })
        .ToListAsync();

    return Results.Ok(history);
})
.WithName("GetHistory")
.WithTags("History")
.Produces<List<FoodScannerAPI.DTOs.HistoryResponseDto>>()
.Produces(401)
.Produces(403);

app.MapPost("/api/profile/restrictions", async (
    HttpContext context,
    FoodScannerAPI.DTOs.ProfileRestrictionsDto request,
    ApplicationDbContext db) =>
{
    if (!context.User.Identity?.IsAuthenticated ?? true)
    {
        return Results.Unauthorized();
    }

    var userId = context.User.FindFirst("sub")?.Value 
        ?? context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value 
        ?? throw new UnauthorizedAccessException("User ID not found in token");

    var profile = await db.UserProfiles.FirstOrDefaultAsync(p => p.UserId == userId);

    if (profile == null)
    {
        profile = new FoodScannerAPI.Models.UserProfile
        {
            UserId = userId,
            Restrictions = request.Restrictions,
            Allergens = request.Allergens,
            UpdatedAt = DateTime.UtcNow
        };
        db.UserProfiles.Add(profile);
    }
    else
    {
        profile.Restrictions = request.Restrictions;
        profile.Allergens = request.Allergens;
        profile.UpdatedAt = DateTime.UtcNow;
    }

    await db.SaveChangesAsync();

    return Results.Ok(new { message = "Profile updated successfully" });
})
.WithName("UpdateProfileRestrictions")
.WithTags("Profile")
.Accepts<FoodScannerAPI.DTOs.ProfileRestrictionsDto>("application/json")
.Produces(200)
.Produces(401);

// Admin endpoints
app.MapGet("/api/admin/ingredients", async (
    HttpContext context,
    ApplicationDbContext db) =>
{
    if (!context.User.Identity?.IsAuthenticated ?? true)
    {
        return Results.Unauthorized();
    }

    // Verificar si es admin (puedes personalizar esta lógica)
    var isAdmin = context.User.IsInRole("admin") 
        || context.User.HasClaim("role", "admin");

    if (!isAdmin)
    {
        return Results.Forbid();
    }

    var ingredients = await db.Ingredients
        .Where(i => i.IsActive)
        .Select(i => new FoodScannerAPI.DTOs.IngredientDto
        {
            Id = i.Id,
            Name = i.Name,
            Category = i.Category,
            Allergens = i.Allergens,
            IsActive = i.IsActive
        })
        .ToListAsync();

    return Results.Ok(ingredients);
})
.WithName("GetIngredients")
.WithTags("Admin")
.Produces<List<FoodScannerAPI.DTOs.IngredientDto>>()
.Produces(401)
.Produces(403);

app.MapPost("/api/admin/ingredients", async (
    HttpContext context,
    FoodScannerAPI.DTOs.CreateIngredientDto request,
    ApplicationDbContext db) =>
{
    if (!context.User.Identity?.IsAuthenticated ?? true)
    {
        return Results.Unauthorized();
    }

    var isAdmin = context.User.IsInRole("admin") 
        || context.User.HasClaim("role", "admin");

    if (!isAdmin)
    {
        return Results.Forbid();
    }

    if (string.IsNullOrWhiteSpace(request.Name))
    {
        return Results.BadRequest(new { error = "Name is required" });
    }

    var ingredient = new FoodScannerAPI.Models.Ingredient
    {
        Name = request.Name,
        Category = request.Category,
        Allergens = request.Allergens,
        IsActive = true,
        CreatedAt = DateTime.UtcNow
    };

    db.Ingredients.Add(ingredient);
    await db.SaveChangesAsync();

    return Results.Created($"/api/admin/ingredients/{ingredient.Id}", new FoodScannerAPI.DTOs.IngredientDto
    {
        Id = ingredient.Id,
        Name = ingredient.Name,
        Category = ingredient.Category,
        Allergens = ingredient.Allergens,
        IsActive = ingredient.IsActive
    });
})
.WithName("CreateIngredient")
.WithTags("Admin")
.Accepts<FoodScannerAPI.DTOs.CreateIngredientDto>("application/json")
.Produces<FoodScannerAPI.DTOs.IngredientDto>(201)
.Produces(401)
.Produces(403)
.Produces(400);

app.Run();

