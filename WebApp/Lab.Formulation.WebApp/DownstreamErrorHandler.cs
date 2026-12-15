using Lab.Formulation.WebApiClient;
using Lab.Platform.Hosting;
// Le client NSwag contient aussi une classe ProblemDetails : on précise laquelle on veut.
using ProblemDetails = Microsoft.AspNetCore.Mvc.ProblemDetails;

namespace Lab.Formulation.WebApp;

// Erreur renvoyée par l'API Formulation : 404 reste 404, le reste devient 502 (Bad Gateway).
public sealed class DownstreamErrorHandler : ILabExceptionHandler<ApiException>
{
    public ProblemDetails Handle(ApiException exception) => new()
    {
        Status = exception.StatusCode == StatusCodes.Status404NotFound
            ? StatusCodes.Status404NotFound
            : StatusCodes.Status502BadGateway,
        Title = "Erreur de l'API Formulation",
        Detail = $"L'API Formulation a répondu {exception.StatusCode}."
    };
}
