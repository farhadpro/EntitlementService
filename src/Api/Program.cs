using Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// ── Configuration ─────────────────────────────────────────────────────────
var neo4jUri      = builder.Configuration["Neo4j:Uri"]      ?? "bolt://localhost:7687";
var neo4jUser     = builder.Configuration["Neo4j:Username"] ?? "neo4j";
var neo4jPassword = builder.Configuration["Neo4j:Password"] ?? "password";

// ── Services ──────────────────────────────────────────────────────────────
builder.Services.AddControllers()
    .AddJsonOptions(opts =>
        opts.JsonSerializerOptions.Converters.Add(
            new System.Text.Json.Serialization.JsonStringEnumConverter()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "Entitlement Service", Version = "v1" });
    var xmlFile = $"{System.Reflection.Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (File.Exists(xmlPath)) c.IncludeXmlComments(xmlPath);
});

builder.Services.AddInfrastructure(neo4jUri, neo4jUser, neo4jPassword);

// ── Pipeline ──────────────────────────────────────────────────────────────
var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "Entitlement Service v1");
    c.RoutePrefix = string.Empty;  // Swagger at root
});

app.MapControllers();
app.Run();
