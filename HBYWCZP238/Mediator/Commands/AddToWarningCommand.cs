using MediatR;

namespace HBYWCZP238.Mediator.Commands
{
    public record AddToWarningCommand(string Message) : IRequest;
}