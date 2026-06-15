using Microsoft.Extensions.DependencyInjection;

namespace ABox.Client.Ui.Features.Tasks;

public static class TasksServiceCollectionExtensions
{
    public static IServiceCollection AddTasks(this IServiceCollection services) =>
        services.AddScoped<TasksApiClient>();
}
