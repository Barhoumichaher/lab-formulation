using Lab.Formulation.WebApiClient;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Lab.Formulation.Tests;

// Test de contrat : le client NSwag généré parle à la vraie DataService, démarrée en mémoire.
// Si le swagger.json ou le client ne correspondent plus à l'API, ces tests échouent.
public class FormulaApiContractTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private FormulationWebApiClient CreateClient()
    {
        var http = factory.CreateClient();
        return new FormulationWebApiClient(http.BaseAddress!.ToString(), http);
    }

    [Fact]
    public async Task GetFormulasAsync_renvoie_les_formules()
    {
        var formulas = await CreateClient().GetFormulasAsync();

        Assert.Contains(formulas, f => f.Code == "F-001" && f.Status == FormulaStatus.Validated);
    }

    [Fact]
    public async Task GetFormulaAsync_formule_inconnue_leve_ApiException_404()
    {
        // ThrowsAnyAsync : NSwag lève ApiException<ProblemDetails>, qui dérive d'ApiException
        var exception = await Assert.ThrowsAnyAsync<ApiException>(
            () => CreateClient().GetFormulaAsync(999));

        Assert.Equal(404, exception.StatusCode);
    }

    [Fact]
    public async Task PriceCurrenciesAsync_utilisateur_us_renvoie_USD()
    {
        var currencies = await CreateClient().PriceCurrenciesAsync("marie.us");

        Assert.Equal(new[] { "USD" }, currencies.ToArray());
    }

    [Fact]
    public async Task CreateFormulaAsync_cree_une_formule_en_brouillon()
    {
        var request = new CreateFormulaRequest { Code = "F-100", Name = "Test" };

        var created = await CreateClient().CreateFormulaAsync(request);

        Assert.Equal("F-100", created.Code);
        Assert.Equal(FormulaStatus.Draft, created.Status);
    }
}
