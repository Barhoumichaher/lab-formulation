namespace Lab.Formulation.DataService.Formulas;
public enum FormulaStatus { Draft, Validated, Archived }
public sealed record FormulaDto(int Id, string Code, string Name, FormulaStatus Status);
public sealed record CreateFormulaRequest(string Code, string Name);