using System.Reflection;
using CourseRegistration.Application;
using CourseRegistration.Application.Interfaces;
using CourseRegistration.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "Course Registration API",
        Version = "v1",
        Description = "Enroll learners, drop registrations, and inspect offering capacity and the FIFO waitlist."
    });

    // Include XML comments so controller/action documentation appears in Swagger.
    var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (File.Exists(xmlPath))
    {
        options.IncludeXmlComments(xmlPath);
    }
});

builder.Services.AddSingleton<IRegistrationRepository, InMemoryRegistrationRepository>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IRegistrationApplicationService, RegistrationService>();
builder.Services.AddProblemDetails();

var app = builder.Build();

// Known application exceptions are mapped by controllers. Unexpected exceptions flow here
// and are rendered as generic Problem Details responses (without leaking exception details).
app.UseExceptionHandler();

// Swagger is intentionally exposed only in Development for this assessment API.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "Course Registration API v1");
        options.RoutePrefix = "swagger";
        options.DocumentTitle = "Course Registration API - Swagger UI";
    });
}

app.MapControllers();
app.Run();

public partial class Program { }
