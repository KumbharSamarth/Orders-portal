using System.Text.Json.Serialization;
using Orders.Api.Models;
using Orders.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.EntityFrameworkCore;
using Orders.Api.Data;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<OrdersDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("Postgres")));
builder.Services.AddScoped<OrderService>();   // Scoped, because DbContext is per request

builder.Services.AddControllers()
    .AddJsonOptions(o =>
        o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter())); // "Pending" not 0

builder.Services.AddCors(o => o.AddPolicy("Frontend", p =>
    p.WithOrigins("http://localhost:5173").AllowAnyHeader().AllowAnyMethod())); // allow React

builder.Services.AddScoped<DocumentService>();

var auth0Domain = builder.Configuration["Auth0:Domain"];

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // Where to download Auth0's public keys to verify token signatures
        options.Authority = $"https://{auth0Domain}/";
        // The token must be issued for OUR API
        options.Audience = builder.Configuration["Auth0:Audience"];
        options.TokenValidationParameters = new TokenValidationParameters
        {
            RoleClaimType = "https://orders-api/roles",   // read roles from our custom claim
            NameClaimType = "sub",
        };
    });

builder.Services.AddAuthorization(o =>
{
    o.AddPolicy("CanEdit",   p => p.RequireRole("Admin", "Technician"));
    o.AddPolicy("AdminOnly", p => p.RequireRole("Admin"));
    o.AddPolicy("CanIngest", p => p.RequireRole("Admin", "Integration"));
    o.AddPolicy("CanRead", p => p.RequireRole("Admin", "Technician", "Viewer"));
});  

var app = builder.Build();

app.UseCors("Frontend");
app.UseAuthentication();   // who are you? (reads the token)
app.UseAuthorization();    // are you allowed? ([Authorize] rules)
app.MapControllers();   // activates the controllers

app.Run();

public partial class Program { }