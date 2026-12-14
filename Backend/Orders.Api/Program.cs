using System.Text.Json.Serialization;
using Orders.Api.Models;
using Orders.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<MongoDbSettings>(builder.Configuration.GetSection("MongoDb"));
builder.Services.AddSingleton<OrderService>();   // one instance for the whole app

builder.Services.AddControllers()
    .AddJsonOptions(o =>
        o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter())); // "Pending" not 0

builder.Services.AddCors(o => o.AddPolicy("Frontend", p =>
    p.WithOrigins("http://localhost:5173").AllowAnyHeader().AllowAnyMethod())); // allow React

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

builder.Services.AddAuthorization();    

var app = builder.Build();

app.UseCors("Frontend");
app.UseAuthentication();   // who are you? (reads the token)
app.UseAuthorization();    // are you allowed? ([Authorize] rules)
app.MapControllers();   // activates the controllers

app.Run();