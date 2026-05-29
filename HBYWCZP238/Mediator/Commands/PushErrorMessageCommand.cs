using MediatR;

namespace HBYWCZP238.Mediator.Commands
{
    public record PushErrorMessageCommand(string Message) : IRequest;
}