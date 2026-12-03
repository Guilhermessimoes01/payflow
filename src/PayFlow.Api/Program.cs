using PayFlow.Application.Payments;
using PayFlow.Infrastructure;
using System.Text.Json.Serialization;

LoadEnvironmentFile();

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false)));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddScoped<IPaymentService, PaymentService>();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.MapControllers();

app.Run();

static void LoadEnvironmentFile()
{
    var currentDirectory = Directory.GetCurrentDirectory();
    var directory = new DirectoryInfo(currentDirectory);
    string? environmentFile = null;

    while (directory is not null)
    {
        if (File.Exists(Path.Combine(directory.FullName, "PayFlow.sln")))
        {
            environmentFile = Path.Combine(directory.FullName, ".env");
            break;
        }

        directory = directory.Parent;
    }

    environmentFile ??= Path.Combine(currentDirectory, ".env");
    if (!File.Exists(environmentFile))
        return;

    var lineNumber = 0;
    foreach (var rawLine in File.ReadLines(environmentFile))
    {
        lineNumber++;
        var line = rawLine.Trim();
        if (line.Length == 0 || line.StartsWith('#'))
            continue;

        var separator = line.IndexOf('=');
        if (separator <= 0)
            throw new InvalidDataException($"Invalid .env entry on line {lineNumber}.");

        var name = line[..separator].Trim();
        var value = line[(separator + 1)..].Trim();
        if (name.Length == 0)
            throw new InvalidDataException($"Invalid .env entry on line {lineNumber}.");

        if (value.Length >= 2
            && ((value[0] == '"' && value[^1] == '"') || (value[0] == '\'' && value[^1] == '\'')))
        {
            value = value[1..^1];
        }

        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(name)))
            Environment.SetEnvironmentVariable(name, value);
    }
}

public partial class Program { }
