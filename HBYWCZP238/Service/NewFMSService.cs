using HBYWCZP238.Data;
using HBYWCZP238.Data.Models;
using HBYWCZP238.Mediator.Commands;
using HBYWCZP238.Mediator.ECS;
using LanguageExt.Common;
using MediatR;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace HBYWCZP238.Service
{
    public class NewFMSService
    {
        private readonly HttpClient _httpClient;
        private readonly string _name;
        private readonly ILogger<NewFMSService> _logger;

        public string Name => _name;

        public NewFMSService(HttpClient httpClient, string name, ILogger<NewFMSService> logger)
        {
            _httpClient = httpClient;
            _name = name;
            _logger = logger;
        }

        /// <summary>
        /// 圆柱产品获取配方
        /// </summary>
        /// <param name="request"></param>
        /// <returns></returns>

        public Task<Result<ScreenRecipeResponse>> ScreenRecipeAsync(ScreenRecipeRequest request) //暂时不用
        {
            return SendFmsRequest<ScreenRecipeResponse>("/api/fms/screen/recipe", request);
        }


        /// <summary>
        /// 筛选后组盘结果上传
        /// </summary>
        /// <param name="request"></param>
        /// <returns></returns>
        public Task<Result<ScreenUploadResponse>> ScreenUploadAsync(ScreenRecipeRequest request)
        {
            return SendFmsRequest<ScreenUploadResponse>("/api/fms/screen/upload", request);
        }

        /// <summary>
        /// 单拆解绑
        /// </summary>
        /// <param name="request"></param>
        /// <returns></returns>
        public Task<Result<MpSplitResponse>> MpSplitAsync(MpSplitRequest request)
        {
            return SendFmsRequest<MpSplitResponse>("/api/fms/mp/split", request);
        }

        /// <summary>
        /// 整盘解绑
        /// </summary>
        /// <param name="request"></param>
        /// <returns></returns>
        public Task<Result<MpUnbindWholeTrayResponse>> MpunbindWholeTrayAsync(MpUnbindWholeTrayRequest request)
        {
            return SendFmsRequest<MpUnbindWholeTrayResponse>("/api/fms/mp/unbindWholeTray", request);
        }

        /// <summary>
        /// 组盘结果上传
        /// </summary>
        /// <param name="request"></param>
        /// <returns></returns>
        public Task<Result<MpUploadResponse>> MpUploadAsync(MpUploadRequest request)
        {
            return SendFmsRequest<MpUploadResponse>("/api/fms/mp/upload", request);
        }

        //  故障开始时间 
        DateTime _lastErrorStartTime = DateTime.Now;
        /// <summary>
        /// 负责日志记录+错误重试
        /// </summary>
        /// <typeparam name="T">必须实现IFmsResponse接口</typeparam>
        /// <param name="api">接口</param>
        /// <param name="data">请求数据</param>
        /// <returns></returns>
        public async Task<Result<T>> SendFmsRequest<T>(string api, object data) where T : IFmsResponse
        {
            LinxContext linxContext = App.GetService<LinxContext>();
            DateTime reqTime = DateTime.Now;
            string req = JsonSerializer.Serialize(data);
            _logger.LogInformation("请求FMS数据: {data}", req);    

            var result = await SendFmsRequest1<T>(api, data);   // 实际发送请求

            WcsLog log = result.Match(
                Succ: s => new WcsLog           // 成功
                {
                    IsSuccess = true,
                    ApiName = api,
                    RequestTime = reqTime,
                    Request = req,
                    Response = JsonSerializer.Serialize(s),
                    ResponseTime = DateTime.Now,
                },
                Fail: f => new WcsLog           // 失败
                {
                    IsSuccess = false,
                    ApiName = api,
                    RequestTime = reqTime,
                    Request = req,
                    Response = f.Message,
                    ResponseTime = DateTime.Now,
                }
            );

            try
            {
                linxContext.WcsLogs.Add(log);
                linxContext.SaveChanges();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "数据保存发生错误");
            }

            var mediator = App.GetService<IMediator>();
            if (result.IsSuccess)
            {
                return result;
            }
            else
            {
                var err = result.Match(Succ: s => "", Fail: f => f.Message);

                _logger.LogWarning($"FMS请求失败: API={api}, Error={err}");

                var wres = await mediator.Send(new WarningBoxCommand(
                    Name + "工作站\n" + $"FMS返回错误信息，发生问题 Error:" + err + "\n点击ok重新发送此请求，点击cancel终止此任务！",
                    Button: System.Windows.MessageBoxButton.OKCancel));

                if (wres == System.Windows.MessageBoxResult.OK)
                {
                    // 重试前可短暂延迟，避免频繁请求
                    await Task.Delay(1000);
                    return await SendFmsRequest<T>(api, data);
                }
                else
                {
                    return result;
                }
            }
        }

        /// <summary>
        /// 负责实际HTTP请求 + 实时状态上报
        /// </summary>
        /// <typeparam name="T">响应类型</typeparam>
        /// <param name="api">API地址</param>
        /// <param name="data">请求数据</param>
        /// <returns>响应结果</returns>
        private async Task<Result<T>> SendFmsRequest1<T>(string api, object data) where T : IFmsResponse
        {
            // 这里需要根据实际的ECS服务器地址配置
            string _url = $"http://{MainStorage.Saves.KeysSave[Name].FMSUrl}{api}";

            _logger.LogInformation("请求ECS地址: {url}", _url);


            // 获取当前设备第一个可用托盘和Mediator
            var firstPallet = MainStorage.Saves.KeysSave[Name].Stage.Pallets.FirstOrDefault(p => p.IsEnable);
            var mediator = App.GetService<IMediator>();

            // 辅助方法：上报设备状态
            async Task ReportStatus(EquipStatus status)
            {
                if (firstPallet != null)
                {
                    await mediator.Send(new EquipStatusReportCommand(Name, firstPallet.InsideNum, status));
                    if (status == EquipStatus.F)
                    {
                        _logger.LogWarning($"设备{Name}上报FMS通信故障");
                    }
                }
            }

            try
            {
                // 发送请求
                var res = await _httpClient.PostAsJsonAsync(_url, data);
                //var res = await _httpClient.PostAsJsonAsync(api, data);

                if (res.IsSuccessStatusCode)        //请求成功
                {
                    _logger.LogInformation("请求FMS成功");
                    var resdata = await res.Content.ReadAsStringAsync();

                    _logger.LogInformation("FMS返回数据: {resdata}", resdata);
                    var response = JsonSerializer.Deserialize<T>(resdata);
                    if (response != null)
                    {
                        if (response.Flag == false || response.Code != 200) 
                        {
                            await ReportStatus(EquipStatus.F);  // 上报故障
                            return new(new EcsException(response.Message));
                        }

                        await ReportStatus(EquipStatus.R);  // 上报运行正常
                        return response;
                    }
                    else
                    {
                        await ReportStatus(EquipStatus.F);  // 上报故障
                        return new(new EcsException("json为空"));
                    }
                }
                else    //请求失败
                {   
                    await ReportStatus(EquipStatus.F);      // 上报故障
                    return new(new EcsException($"请求ECS失败, {res.StatusCode}"));
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "请求ECS异常");
                await ReportStatus(EquipStatus.F);  // 上报故障
                return new(new EcsException($"请求ECS异常, {ex.Message}"));
            }
        }
    }
}
