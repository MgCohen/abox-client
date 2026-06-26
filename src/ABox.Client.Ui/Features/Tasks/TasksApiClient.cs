using ABox.Client.Ui.Core.Data;

namespace ABox.Client.Ui.Features.Tasks;

// Reads through ApiQuery exactly as production will. SWAP TO REAL: add `HttpClient http` and
// repoint the fetch to http.GetFromJsonAsync<TaskDto[]>($"projects/{projectId}/tasks", c)!,
// then delete TaskDto.cs + TasksStubData.cs and bind the ABox.Api contract.
public sealed class TasksApiClient(ApiQuery query)
{
    public Task<TaskDto[]> ActiveAsync(Guid projectId) =>
        query.GetAsync(CacheKeys.Tasks(projectId), _ => TasksStubData.ActiveAsync(projectId), TimeSpan.FromSeconds(30));
}
