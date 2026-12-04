namespace TaskFlow.Domain.Enums;

/// <summary>
/// The subscription plan a tenant is on. The database is the source of truth for
/// this value and it is updated only from verified Stripe webhook events.
/// </summary>
public enum PlanType
{
    Free = 0,
    Pro = 1
}
