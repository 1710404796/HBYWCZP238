using HBYWCZP238.Mediator.Commands;
using HBYWCZP238.Mediator.ECS;
using HBYWCZP238.Models.CZPallet;
using HBYWCZP238.Models.ECS;
using HBYWCZP238.Service;
using HBYWCZP238.Utils;
using MediatR;
using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace HBYWCZP238.Mediator.Handlers.ECS
{
    /// <summary>
    /// 设备状态上报处理：
    /// 1) 任一工位故障时整机按故障上报
    /// 2) 故障状态保证携带错误码
    /// 3) 故障恢复时回传上一次错误码
    /// </summary>
    internal class EquipStatusReportCommandHandler(IHBECSServiceFactory hBECSServiceFactory,
        IMediator mediator) : IRequestHandler<EquipStatusReportCommand, bool>
    {
        // 按设备号缓存最近一次故障码，用于恢复上报时透传
        private static readonly ConcurrentDictionary<string, string> LastFaultCodeByEquipNum = new(StringComparer.OrdinalIgnoreCase);

        public async Task<bool> Handle(EquipStatusReportCommand request, CancellationToken cancellationToken)
        {
            var hbecsService = hBECSServiceFactory.Create(request.Key);
            var newECSService = hbecsService.NewECSService;

            var pallet = CZPUtils.GetPalletByInsideNum(request.Key, request.InsideStationNum);
            if (pallet == null)
            {
                throw new Exception($"{request.Key},{request.InsideStationNum}托盘不存在");
            }
            pallet.TempData["EquipStatus"] = request.EquipStatus;
            if (request.ErrorCode > 0)
            {
                pallet.TempData["EquipLastErrorCode"] = request.ErrorCode.ToString();
            }

            var equipNum = MainStorage.Saves.KeysSave[request.Key].EquipNum;            // 获取当前工位ECS设备号
            var stations = MainStorage.Saves.KeysSave[request.Key].Stage.Stations;      // 拿到工位列表，过滤出启用的工位
            var enabledStations = stations.Filter(stations => stations.IsEnable);       // 获取启用工位的状态，判断是否有故障
            var hasFaultStation = enabledStations.Any(stations =>                       // 访问该工位的临时数据字典，然后从中获取设备状态。
                stations.TempData.TryGetValue("EquipStatus", out var statusObj)
                && statusObj is EquipStatus status
                && status == EquipStatus.F
            );

            var statusForReport = hasFaultStation ? EquipStatus.F : request.EquipStatus;
            var errorCode = BuildErrorCode(equipNum, request, pallet, statusForReport);
            var errorMsg = BuildErrorMsg(request, statusForReport);

            if (statusForReport == EquipStatus.F && !string.IsNullOrWhiteSpace(errorCode))
            {
                pallet.TempData["EquipLastErrorCode"] = errorCode;
            }
            return (await newECSService.EquipStatusReportAsync([new EquipStatusRequest(request.Key)
            {
                TrayCode = pallet.PalletCode,
                Location = pallet.OutsideStationNum.ToString(),
                StatusEnum = statusForReport,
                ErrorCode = errorCode ?? string.Empty,
                ErrorMsg = errorMsg ?? string.Empty,
            }])).Map(request => true).IfFail(ex =>
            {
                mediator.Send(new WcsDataWarningBoxCommand($"托盘{pallet.PalletCode}状态上报MES失败: {ex.Message}")).Wait();
                return false;
            });
        }

        /// <summary>
        /// 组装 ErrorCode：
        /// - 故障态：优先当前错误码，再取工位缓存/设备缓存，最后兜底 99
        /// - 非故障态：优先当前错误码，否则带上并清空最近一次故障码
        /// </summary>
        private static string? BuildErrorCode(string equipNum, EquipStatusReportCommand request, Pallet pallet, EquipStatus statusForReport)
        {
            if (statusForReport == EquipStatus.F)
            {
                var code = request.ErrorCode > 0 ? request.ErrorCode.ToString() : null;

                if (string.IsNullOrWhiteSpace(code) &&
                    pallet.TempData.TryGetValue("EquipLastErrorCode", out var lastCodeObj) &&
                    lastCodeObj is string lastCode &&
                    !string.IsNullOrWhiteSpace(lastCode))
                {
                    code = lastCode;
                }

                if (string.IsNullOrWhiteSpace(code) &&
                    LastFaultCodeByEquipNum.TryGetValue(equipNum, out var cachedCode) &&
                    !string.IsNullOrWhiteSpace(cachedCode))
                {
                    code = cachedCode;
                }

                code ??= "99";
                LastFaultCodeByEquipNum[equipNum] = code;
                return code;
            }

            if (request.ErrorCode > 0)
            {
                var code = request.ErrorCode.ToString();
                LastFaultCodeByEquipNum[equipNum] = code;
                return code;
            }

            if (LastFaultCodeByEquipNum.TryRemove(equipNum, out var recoveredCode))
            {
                return recoveredCode;
            }

            return null;
        }

        /// <summary>
        /// 组装 ErrorMsg：优先命令携带文本；故障且有错误码时尝试从错误码表取描述
        /// </summary>
        private static string? BuildErrorMsg(EquipStatusReportCommand request, EquipStatus statusForReport)
        {
            if (!string.IsNullOrWhiteSpace(request.ErrorMsg))
            {
                return request.ErrorMsg;
            }

            if (statusForReport == EquipStatus.F && request.ErrorCode > 0)
            {
                return MainStorage.GetError(request.ErrorCode.ToString());
            }

            return null;
        }
    }
}
