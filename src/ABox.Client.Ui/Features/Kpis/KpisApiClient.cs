using ABox.Client.Ui.Core.Data;

namespace ABox.Client.Ui.Features.Kpis;

// Reads through ApiQuery exactly as production will. SWAP TO REAL: add `HttpClient http` and
// repoint the fetch to http.GetFromJsonAsync<KpiDto[]>($"projects/{projectId}/kpis", c)!,
// then delete KpiDto.cs + KpisStubData.cs and bind the vendored contract.
public sealed class KpisApiClient(ApiQuery query)
{
    public Task<KpiDto[]> GetAsync(Guid projectId) =>
        query.GetAsync(CacheKeys.Kpis(projectId), _ => KpisStubData.ForAsync(projectId), TimeSpan.FromSeconds(30));
}
