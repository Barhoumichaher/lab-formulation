namespace Lab.Formulation.DataService.Formulas;
public interface IFormulaRepository
{
IReadOnlyList<FormulaDto> GetAll();
FormulaDto? Find(int id);
FormulaDto Add(CreateFormulaRequest request);
}
// Enregistrée automatiquement par AddLabRepositories() : le nom finit par « Repository »
// et la classe implémente « IFormulaRepository ».
public sealed class FormulaRepository : IFormulaRepository
{
private static readonly List<FormulaDto> Formulas =
[
new(1, "F-001", "Crème hydratante", FormulaStatus.Validated),
new(2, "F-002", "Sérum vitamine C", FormulaStatus.Draft),
new(3, "F-003", "Shampooing doux", FormulaStatus.Archived)
];
private static readonly Lock Gate = new();
public IReadOnlyList<FormulaDto> GetAll()
{
lock (Gate) return Formulas.ToList();
}
public FormulaDto? Find(int id)
{
lock (Gate) return Formulas.FirstOrDefault(f => f.Id == id);
}
public FormulaDto Add(CreateFormulaRequest request)
{
lock (Gate)
{
var id = Formulas.Max(f => f.Id) + 1;
var formula = new FormulaDto(id, request.Code, request.Name, FormulaStatus.Draft);
Formulas.Add(formula);
return formula;
}
}
}