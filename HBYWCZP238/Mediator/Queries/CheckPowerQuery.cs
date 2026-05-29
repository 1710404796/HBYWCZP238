using HBYWCZP238.Attritubes;
using LinxUniverse.Mediator;
using MediatR;

namespace HBYWCZP238.Mediator.Queries
{
    [NotLog]
    //public record CheckPowerQuery(PowerEnum PowerEnum): IRequest<bool>;
    public record CheckPowerQuery(PowerEnum PowerEnum) : IRequest<bool>;
}