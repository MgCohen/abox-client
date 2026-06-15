namespace ABox.Client.Ui.Features.Kpis;

// STUB: canned KPIs (with a small latency so the loading state is real) until the server
// endpoint exists. Delete on swap; the client keeps the same ApiQuery key + staleTime.
internal static class KpisStubData
{
    public static async Task<KpiDto[]> ForAsync(Guid projectId)
    {
        await Task.Delay(300);
        return
        [
            new KpiDto("Open runs", "14"),
            new KpiDto("Success", "86%"),
            new KpiDto("Agents", "3"),
        ];
    }
}
