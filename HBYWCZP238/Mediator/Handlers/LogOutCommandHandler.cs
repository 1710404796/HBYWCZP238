using HBYWCZP238.Mediator.Commands;
using LinxUniverse.Auth;
using MediatR;

namespace HBYWCZP238.Mediator.Handlers
{
    public class LogOutCommandHandler(LinxAuthenticationStateProvider authenticationStateProvider) : IRequestHandler<LogOutCommand>
    {
        public Task Handle(LogOutCommand request, CancellationToken cancellationToken)
        {
            (authenticationStateProvider as StandLinxAuthenticationStateProvider).ForceSignOut();
            return Task.CompletedTask;
        }
    }
}