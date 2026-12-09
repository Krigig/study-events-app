using System.Reflection;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using WebApi.Application.Models;
using WebApi.Application;
using WebApi.Infrastructure;
using WebApi.Presentation.Middleware;

var builder = WebApplication.CreateBuilder(args);

// Контроллеры и единый формат ошибок (ProblemDetails)
builder.Services.AddControllers().AddJsonOptions(options =>
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();

builder.Services.AddApplicationServices();
builder.Services.AddInfrastructureServices(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

// Swagger: XML-комментарии из сборки попадают в описания эндпоинтов и схем
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    options.IncludeXmlComments(xmlPath);
    options.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory,
        $"{typeof(EventResponse).Assembly.GetName().Name}.xml"));
});

var app = builder.Build();

await app.Services.ApplyInfrastructureMigrationsAsync();

// Swagger UI доступен на /swagger только в окружении разработки
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Глобальный обработчик исключений первым в pipeline — перехватывает
// необработанные исключения всех последующих компонентов
app.UseMiddleware<GlobalExceptionHandlingMiddleware>();

app.UseStatusCodePages(); // Единый формат ошибок (ProblemDetails) для пустых 4xx-ответов
app.UseHttpsRedirection();
app.MapControllers();

app.Run();
