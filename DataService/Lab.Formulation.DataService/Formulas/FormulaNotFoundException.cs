using Lab.Platform.Hosting;
using Microsoft.AspNetCore.Mvc;
namespace Lab.Formulation.DataService.Formulas;
public sealed class FormulaNotFoundException(int id) : Exception($"La formule {id} n'existe pas.")
{
public int Id { get; } = id;
}
// Utilisé par AddLabExceptionHandler : transforme l'exception en réponse 404
public sealed class FormulaNotFoundHandler : ILabExceptionHandler<FormulaNotFoundException>
{
public ProblemDetails Handle(FormulaNotFoundException exception) => new()
{
Status = StatusCodes.Status404NotFound,
Title = "Formule introuvable",
Detail = exception.Message
};
}