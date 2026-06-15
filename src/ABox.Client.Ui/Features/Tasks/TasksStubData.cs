namespace ABox.Client.Ui.Features.Tasks;

// STUB: canned active tasks (with a small latency) until the server endpoint exists.
// Delete on swap; the client keeps the same ApiQuery key + staleTime.
internal static class TasksStubData
{
    public static async Task<TaskDto[]> ActiveAsync(Guid projectId)
    {
        await Task.Delay(500);
        return
        [
            new TaskDto("Build the splash intro", "running"),
            new TaskDto("Wire the projects API", "queued"),
            new TaskDto("Vendor shared contracts", "done"),
        ];
    }
}
