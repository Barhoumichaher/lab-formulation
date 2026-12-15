using Lab.Formulation.DataService.Formulas;
using Lab.Platform.Caching;
using Lab.Platform.Hosting;

var builder = WebApplication.CreateBuilder(args);

// Méthodes fournies par les paquets de la plateforme
builder.AddLabEnvironment();
builder.Services.AddLabHealthChecks();
builder.Services.AddLabDistributedCache();
builder.Services.AddLabRepositories();   // trouve FormulaRepository dans CE projet
builder.Services.AddLabExceptionHandler<FormulaNotFoundException, FormulaNotFoundHandler>();

// Description OpenAPI (swagger.json) produite par NSwag
builder.Services.AddEndpointsApiExplorer();   // obligatoire avec les API minimales
builder.Services.AddOpenApiDocument(options => options.Title = "Formulation DataService");

var app = builder.Build();

app.UseLabExceptionHandling();
app.UseOpenApi();      // /swagger/v1/swagger.json
app.UseSwaggerUi();    // /swagger
app.MapLabHealthChecks();
app.MapFormulaEndpoints();

app.Run();

// Rend la classe Program visible pour les tests d'intégration
public partial class Program;