using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Lab.Formulation.WebApiClient;

// Écrit à la main, à côté du code généré (ne jamais modifier le dossier Generated).
public static class ServicesExtensions
{
    public const string ConfigurationKey = "Apis:Formulation";

    /// <summary>
    /// Enregistre IFormulationWebApiClient.
    /// withDelegation = true : l'appel porte l'identité de l'utilisateur (en-tête Authorization).
    /// withDelegation = false : compte de service (batchs, traitements sans utilisateur).
    /// </summary>
    public static IHttpClientBuilder ConfigureFormulationClient(
        this IServiceCollection services,
        IConfiguration configuration,
        bool withDelegation)
    {
        var baseUrl = configuration[ConfigurationKey]
            ?? throw new InvalidOperationException($"La clé '{ConfigurationKey}' est absente.");

        services.AddHttpContextAccessor();
        var builder = services.AddHttpClient<IFormulationWebApiClient, FormulationWebApiClient>(
            (http, _) => new FormulationWebApiClient(baseUrl, http));

        if (withDelegation)
            builder.AddHttpMessageHandler(sp =>
                new UserDelegationHandler(sp.GetRequiredService<IHttpContextAccessor>()));
        else
            builder.ConfigureHttpClient(http =>
                http.DefaultRequestHeaders.Add("X-Service-Account", "lab-batch"));

        return builder;
    }
}

// Recopie l'en-tête Authorization de la requête reçue sur l'appel sortant.
internal sealed class UserDelegationHandler(IHttpContextAccessor accessor) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var authorization = accessor.HttpContext?.Request.Headers.Authorization.ToString();
        if (!string.IsNullOrEmpty(authorization))
            request.Headers.TryAddWithoutValidation("Authorization", authorization);
        return base.SendAsync(request, cancellationToken);
    }
}
