using System.Net;
using System.Text;
using Lab.Formulation.WebApiClient;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Lab.Formulation.Tests;

public class ServicesExtensionsTests
{
    private const string Url = "http://formulation.test/";

    private static IConfiguration Configuration(string? url) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [ServicesExtensions.ConfigurationKey] = url
            })
            .Build();

    [Fact]
    public void ConfigureFormulationClient_sans_adresse_leve_une_exception()
    {
        var services = new ServiceCollection();

        var exception = Assert.Throws<InvalidOperationException>(
            () => services.ConfigureFormulationClient(Configuration(null), withDelegation: true));

        Assert.Contains("Apis:Formulation", exception.Message);
    }

    [Fact]
    public async Task Avec_delegation_l_en_tete_Authorization_est_transmis()
    {
        var api = new FakeApi();
        var services = new ServiceCollection();
        services
            .ConfigureFormulationClient(Configuration(Url), withDelegation: true)
            .ConfigurePrimaryHttpMessageHandler(() => api);
        var provider = services.BuildServiceProvider();

        provider.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext
        {
            Request = { Headers = { Authorization = "Bearer jeton-utilisateur" } }
        };
        var client = provider.GetRequiredService<IFormulationWebApiClient>();
        await client.PriceCurrenciesAsync("marie");

        var sent = api.LastRequest!.Headers.Authorization?.ToString();
        Assert.Equal("Bearer jeton-utilisateur", sent);
    }

    [Fact]
    public async Task Sans_delegation_le_compte_de_service_est_utilise()
    {
        var api = new FakeApi();
        var services = new ServiceCollection();
        services
            .ConfigureFormulationClient(Configuration(Url), withDelegation: false)
            .ConfigurePrimaryHttpMessageHandler(() => api);
        var provider = services.BuildServiceProvider();

        var client = provider.GetRequiredService<IFormulationWebApiClient>();
        await client.PriceCurrenciesAsync("batch");

        Assert.Null(api.LastRequest!.Headers.Authorization);
        Assert.Equal("lab-batch", api.LastRequest.Headers.GetValues("X-Service-Account").Single());
    }

    // Fausse API : mémorise la requête reçue et renvoie ["EUR"]
    private sealed class FakeApi : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("[\"EUR\"]", Encoding.UTF8, "application/json")
            });
        }
    }
}
