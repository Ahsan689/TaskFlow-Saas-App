using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using TaskFlow.Application.Features.Auth;
using TaskFlow.Application.Features.Projects;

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

        // Boundary validators, resolved by the API's validation step.
        services.AddScoped<IValidator<CreateProjectRequest>, CreateProjectValidator>();
        services.AddScoped<IValidator<RegisterRequest>, RegisterValidator>();
        services.AddScoped<IValidator<LoginRequest>, LoginValidator>();

        return services;
    }
}
