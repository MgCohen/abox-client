namespace ABox.Client.Ui.Features.Agents;

// STUB: canned agents (with a small latency) until the server endpoint exists.
// Delete on swap; the client keeps the same ApiQuery key + staleTime.
internal static class AgentsStubData
{
    public static async Task<AgentDto[]> ForAsync(Guid projectId)
    {
        await Task.Delay(400);
        return
        [
            new AgentDto("Planner", "idle"),
            new AgentDto("Builder", "working"),
            new AgentDto("Reviewer", "idle"),
        ];
    }
}
