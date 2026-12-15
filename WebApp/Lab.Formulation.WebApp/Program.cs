using Lab.Formulation.WebApiClient;
using Lab.Formulation.WebApp;
using Lab.Platform.Hosting;

var builder = WebApplication.CreateBuilder(args);

builder.AddLabEnvironment();
builder.Services.AddLabHealthChecks();
builder.Services.AddLabExceptionHandler<ApiException, DownstreamErrorHandler>();
builder.Services.ConfigureFormulationClient(builder.Configuration, withDelegation: true);

var app = builder.Build();

app.UseLabExceptionHandling();
app.MapLabHealthChecks();

app.MapGet("/formulas/{id:int}/summary", async (
    int id,
    string username,
    IFormulationWebApiClient client,
    CancellationToken cancellationToken) =>
{
    var formula = await client.GetFormulaAsync(id, cancellationToken);
    var currencies = await client.PriceCurrenciesAsync(username, cancellationToken);
    return new FormulaSummary(
        formula.Code, formula.Name, formula.Status.ToString(), [.. currencies]);
});

app.Run();

public partial class Program;
