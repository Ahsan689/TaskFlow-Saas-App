using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using TaskFlow.Application.Features.Auth;
using TaskFlow.Application.Features.Members;
using TaskFlow.Application.Features.Projects;
using TaskFlow.Application.Features.Tasks;

namespace TaskFlow.Application;

/// <summary>
/// Registers the Application layer's services (business logic and validators).
/// Called from the API composition root alongside <c>AddInfrastructure</c>.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IProjectService, ProjectService>();
        services.AddScoped<ITaskService, TaskService>();

        // Boundary validators, resolved by the API's validation step.
        services.AddScoped<IValidator<CreateProjectRequest>, CreateProjectValidator>();
        services.AddScoped<IValidator<UpdateProjectRequest>, UpdateProjectValidator>();
        services.AddScoped<IValidator<CreateTaskRequest>, CreateTaskValidator>();
        services.AddScoped<IValidator<UpdateTaskRequest>, UpdateTaskValidator>();
        services.AddScoped<IValidator<UpdateTaskStatusRequest>, UpdateTaskStatusValidator>();
        services.AddScoped<IValidator<RegisterRequest>, RegisterValidator>();
        services.AddScoped<IValidator<LoginRequest>, LoginValidator>();
        services.AddScoped<IValidator<AddMemberRequest>, AddMemberValidator>();
        services.AddScoped<IValidator<UpdateMemberRoleRequest>, UpdateMemberRoleValidator>();

        return services;
    }
}
