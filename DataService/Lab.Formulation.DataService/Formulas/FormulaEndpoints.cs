using Lab.Platform.Caching;
namespace Lab.Formulation.DataService.Formulas;
public static class FormulaEndpoints
{
public static void MapFormulaEndpoints(this IEndpointRouteBuilder app)
{
var formulas = app.MapGroup("/api/formulas").WithTags("Formulas");
// WithName donne le nom de l'opération OpenAPI, donc le nom de la méthode du client NSwag
formulas.MapGet("/", (IFormulaRepository repository) => repository.GetAll())
.WithName("GetFormulas");
formulas.MapGet("/{id:int}", (int id, IFormulaRepository repository) =>
repository.Find(id) ?? throw new FormulaNotFoundException(id))
.WithName("GetFormula")
.ProducesProblem(StatusCodes.Status404NotFound);
formulas.MapPost("/", (CreateFormulaRequest request, IFormulaRepository repository) =>
{
var created = repository.Add(request);
return TypedResults.Created($"/api/formulas/{created.Id}", created);
})
.WithName("CreateFormula");
app.MapGet("/api/price-currencies", (
string username,
ILabCache cache,
CancellationToken cancellationToken) =>
cache.GetOrSetAsync(
$"currencies:{username}",
_ => Task.FromResult(CurrenciesOf(username)),
TimeSpan.FromMinutes(10),
cancellationToken))
.WithTags("PriceCurrencies")
.WithName("PriceCurrencies");
}
// Règle de démonstration : les comptes « .us » ne voient que le dollar
private static string[] CurrenciesOf(string username) =>
username.EndsWith(".us") ? ["USD"] : ["EUR", "USD"];
}