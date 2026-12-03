using Cortex.Mediator.Notifications;
using Microsoft.Extensions.DependencyInjection;
using RentBuild.Platform.Shared.Application.Events;
using RentBuild.Platform.Shared.Infrastructure.Events;
using Xunit;
namespace RentBuild.Platform.Tests.Integration;

public sealed class DomainEventMediatorTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public void EachDomainEventHandlerIsRegisteredOnce()
    {
        using var scope = factory.Services.CreateScope();
        var handlers = scope.ServiceProvider.GetServices<INotificationHandler<DomainEventRaised>>().Select(h => h.GetType()).ToList();
        Assert.Equal(2, handlers.Count);
        Assert.Contains(typeof(DomainEventLogHandler), handlers);
        Assert.Contains(typeof(InboxNotificationHandler), handlers);
    }
}
