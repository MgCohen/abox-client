using ABox.Client.Ui.Core.Data;

namespace ABox.Client.Ui.Features.Agents;

// Reads through ApiQuery exactly as production will. SWAP TO REAL: add `HttpClient http` and
// repoint the fetch to http.GetFromJsonAsync<AgentDto[]>($"projects/{projectId}/agents", c)!,
// then delete AgentDto.cs + AgentsStubData.cs and bind the vendored contract.
public sealed class AgentsApiClient(ApiQuery query)
{
    public Task<AgentDto[]> GetAsync(Guid projectId) =>
        query.GetAsync(CacheKeys.Agents(projectId), _ => AgentsStubData.ForAsync(projectId), TimeSpan.FromSeconds(30));
}
