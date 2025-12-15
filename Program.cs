using System.Text;
using LETRIX.API.Data;
using LETRIX.API.Dtos;
using LETRIX.API.Models;
using LETRIX.API.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        sql => sql.EnableRetryOnFailure(
            maxRetryCount: 5,
            maxRetryDelay: TimeSpan.FromSeconds(10),
            errorNumbersToAdd: null
        )
    )
);

builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<JwtTokenService>();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();


builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
#pragma warning disable CS8604 
        options.TokenValidationParameters = new()
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]))
        };
#pragma warning restore CS8604 
    });

builder.Services.AddAuthorization();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (InvalidOperationException ex)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsJsonAsync(new { error = ex.Message });
    }
    catch (UnauthorizedAccessException ex)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await context.Response.WriteAsJsonAsync(new { error = ex.Message });
    }
    catch (Exception)
    {
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsJsonAsync(new { error = "Erro interno no servidor." });
    }
});


app.MapPost("/api/auth/register", async (AuthService authService, RegisterUserRequest request) =>
{
    var user = await authService.RegisterAsync(request);
    return Results.Created($"/api/users/{user.Id}", new { user.Id, user.Name, user.Email });
})
.WithName("Register")
.WithTags("Auth");

// Auth: login
app.MapPost("/api/auth/login", async (AuthService authService, LoginRequest request) =>
{
    var token = await authService.LoginAsync(request);
    return Results.Ok(new { token });
})
.WithName("Login")
.WithTags("Auth");

app.MapGet("/api/words", async (AppDbContext db) =>
{
    var words = await db.Words
        .Select(w => new WordResponse
        {
            Id = w.Id,
            Text = w.Text,
            Category = w.Category,
            Difficulty = w.Difficulty
        }).ToListAsync();

    return Results.Ok(words);
})
.WithName("GetWords")
.WithTags("Words");

app.MapGet("/api/words/{id:int}", async (int id, AppDbContext db) =>
{
    var word = await db.Words.FindAsync(id);
    if (word is null) return Results.NotFound();

    return Results.Ok(new WordResponse
    {
        Id = word.Id,
        Text = word.Text,
        Category = word.Category,
        Difficulty = word.Difficulty
    });
})
.WithName("GetWordById")
.WithTags("Words");

app.MapPost("/api/words", async (WordRequest request, AppDbContext db) =>
{
    var word = new Word
    {
        Text = request.Text,
        Category = request.Category,
        Difficulty = request.Difficulty
    };

    db.Words.Add(word);
    await db.SaveChangesAsync();

    return Results.Created($"/api/words/{word.Id}", new WordResponse
    {
        Id = word.Id,
        Text = word.Text,
        Category = word.Category,
        Difficulty = word.Difficulty
    });
})
.RequireAuthorization()
.WithName("CreateWord")
.WithTags("Words");

app.MapPut("/api/words/{id:int}", async (int id, WordRequest request, AppDbContext db) =>
{
    var word = await db.Words.FindAsync(id);
    if (word is null) return Results.NotFound();

    word.Text = request.Text;
    word.Category = request.Category;
    word.Difficulty = request.Difficulty;

    await db.SaveChangesAsync();
    return Results.NoContent();
})
.RequireAuthorization()
.WithName("UpdateWord")
.WithTags("Words");

app.MapDelete("/api/words/{id:int}", async (int id, AppDbContext db) =>
{
    var word = await db.Words.FindAsync(id);
    if (word is null) return Results.NotFound();

    db.Words.Remove(word);
    await db.SaveChangesAsync();
    return Results.NoContent();
})
.RequireAuthorization()
.WithName("DeleteWord")
.WithTags("Words");

app.Run();
