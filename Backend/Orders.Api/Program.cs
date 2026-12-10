using System.Text.Json.Serialization;
using Orders.Api.Models;
using Orders.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<MongoDbSettings>(builder.Configuration.GetSection("MongoDb"));
builder.Services.AddSingleton<OrderService>();   // one instance for the whole app

builder.Services.AddControllers()
    .AddJsonOptions(o =>
        o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter())); // "Pending" not 0

builder.Services.AddCors(o => o.AddPolicy("Frontend", p =>
    p.WithOrigins("http://localhost:5173").AllowAnyHeader().AllowAnyMethod())); // allow React

var app = builder.Build();

app.UseCors("Frontend");
app.MapControllers();   // activates the controllers

app.Run();