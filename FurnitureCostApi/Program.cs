using System.Text.Json.Serialization;
using FluentValidation;
using FurnitureCostApi.Data;
using FurnitureCostApi.Services;
using FurnitureCostApi.Validators;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers().AddJsonOptions(options =>
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false)));
builder.Services.AddSwaggerGen();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ValidationExceptionHandler>();
builder.Services.AddValidatorsFromAssemblyContaining<MaterialRequestValidator>();
builder.Services.Configure<PlanningOptions>(builder.Configuration.GetSection("Planning"));
builder.Services.AddScoped<PlanService>();
builder.Services.AddSingleton<PlanQueue>();
builder.Services.AddHostedService<PlanWorker>();
builder.Services.AddDbContextFactory<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default")));

var app = builder.Build();

app.UseExceptionHandler();

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    if (app.Environment.IsDevelopment())
        await SampleData.AddMaterialsAsync(db);
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapControllers();

app.Run();

public partial class Program;
