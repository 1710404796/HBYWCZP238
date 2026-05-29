using HBYWCZP238.Data;
using HBYWCZP238.Data.Models;
using HBYWCZP238.Mediator.Commands;
using MediatR;
using Microsoft.Extensions.Logging;

namespace HBYWCZP238.Mediator.Handlers
{
    public class AddToWarningCommandHandler(LinxContext context, ILogger<AddToWarningCommandHandler> logger) : IRequestHandler<AddToWarningCommand>
    {
        public async Task Handle(AddToWarningCommand request, CancellationToken cancellationToken)
        {
            context.WarningLogs.Add(new WarningLog
            {
                Message = request.Message
            });
            try
            {
                var rows = await context.SaveChangesAsync();
                if (rows == 0)
                {
                    logger.LogWarning("写入报警日志失败");
                }
            }
            catch (Exception ex)
            {
                logger.LogError("写入报警发生错误 ex: {ex}", ex.Message);
            }

        }
    }
}