# Lab.Formulation.WebApiClient 1.0.0

<!-- Fichier généré par tools/NugetCatalog. Ne pas modifier à la main : relancer le générateur. -->

> Client de l'API Formulation DataService, généré par NSwag.

- **Installation** : `<PackageReference Include="Lab.Formulation.WebApiClient" Version="1.0.0" />`
- **Framework requis** : `Microsoft.AspNetCore.App`
- **Framework cible lu** : `net10.0`
- **Espaces de noms** : `Lab.Formulation.WebApiClient`

## Référence de l'API publique

### Espace de noms `Lab.Formulation.WebApiClient`

#### `ApiException` (exception d'API, NSwag)

**Constructeurs**

- `public ApiException(string message, int statusCode, string response, IReadOnlyDictionary<string, IEnumerable<string>> headers, Exception innerException)`

**Propriétés**

- `public int StatusCode { get; }`
- `public string Response { get; }`
- `public IReadOnlyDictionary<string, IEnumerable<string>> Headers { get; }`

#### `ApiException<TResult>` (exception d'API, NSwag)

**Constructeurs**

- `public ApiException(string message, int statusCode, string response, IReadOnlyDictionary<string, IEnumerable<string>> headers, TResult result, Exception innerException)`

**Propriétés**

- `public TResult Result { get; }`

#### `CreateFormulaRequest` (DTO, NSwag)

**Propriétés**

- `public string Code { get; set; }`
- `public string Name { get; set; }`

#### `FormulaDto` (DTO, NSwag)

**Propriétés**

- `public int Id { get; set; }`
- `public string Code { get; set; }`
- `public string Name { get; set; }`
- `public FormulaStatus Status { get; set; }`

#### `FormulaStatus` (énumération, NSwag)

**Constantes et champs**

- `public int value__`
- `public const FormulaStatus Draft = 0`
- `public const FormulaStatus Validated = 1`
- `public const FormulaStatus Archived = 2`

#### `FormulationWebApiClient` (client d'API, NSwag)

**Constructeurs**

- `public FormulationWebApiClient(string baseUrl, HttpClient httpClient)`

**Propriétés**

- `public string BaseUrl { get; set; }`

**Méthodes**

- `public Task<ICollection<string>> PriceCurrenciesAsync(string username, CancellationToken cancellationToken = default)` → **`GET api/price-currencies?username={username}`**
- `public Task<ICollection<FormulaDto>> GetFormulasAsync(CancellationToken cancellationToken = default)` → **`GET api/formulas`**
- `public Task<FormulaDto> CreateFormulaAsync(CreateFormulaRequest request, CancellationToken cancellationToken = default)` → **`POST api/formulas`**
- `public Task<FormulaDto> GetFormulaAsync(int id, CancellationToken cancellationToken = default)` → **`GET api/formulas/{id}`**

#### `IFormulationWebApiClient` (interface de client d'API, NSwag)

**Méthodes**

- `Task<ICollection<string>> PriceCurrenciesAsync(string username, CancellationToken cancellationToken = default)` → **`GET api/price-currencies?username={username}`**
- `Task<ICollection<FormulaDto>> GetFormulasAsync(CancellationToken cancellationToken = default)` → **`GET api/formulas`**
- `Task<FormulaDto> CreateFormulaAsync(CreateFormulaRequest request, CancellationToken cancellationToken = default)` → **`POST api/formulas`**
- `Task<FormulaDto> GetFormulaAsync(int id, CancellationToken cancellationToken = default)` → **`GET api/formulas/{id}`**

#### `ProblemDetails` (DTO, NSwag)

**Propriétés**

- `public string Type { get; set; }`
- `public string Title { get; set; }`
- `public int? Status { get; set; }`
- `public string Detail { get; set; }`
- `public string Instance { get; set; }`

#### `ServicesExtensions` (classe statique)

**Constantes et champs**

- `public const string ConfigurationKey = "Apis:Formulation"`

**Méthodes**

- `public static IHttpClientBuilder ConfigureFormulationClient(this IServiceCollection services, IConfiguration configuration, bool withDelegation)` : Enregistre IFormulationWebApiClient. withDelegation = true : l'appel porte l'identité de l'utilisateur (en-tête Authorization). withDelegation = false : compte de service (batchs, traitements sans utilisateur).

