using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using NetworkMonitor.Core.DTOs;

namespace NetworkMonitor.Client.Services;

public class ApiClientService
{
    private readonly HttpClient _http;
    private readonly JsonSerializerOptions _jsonOptions;

    public ApiClientService()
    {
        _http = new HttpClient
        {
            BaseAddress = new Uri("http://localhost:5000/"),
            Timeout = TimeSpan.FromSeconds(5)
        };

        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };
    }

    public async Task<DashboardSummaryDto?> GetDashboardAsync()
    {
        try
        {
            return await _http.GetFromJsonAsync<DashboardSummaryDto>("api/services/dashboard", _jsonOptions);
        }
        catch
        {
            return null;
        }
    }

    public async Task<List<HistoryMetricDto>> GetServiceHistoryAsync(int serviceId, int minutes = 60)
    {
        try
        {
            var res = await _http.GetFromJsonAsync<List<HistoryMetricDto>>(
                $"api/services/{serviceId}/history?minutes={minutes}", _jsonOptions);
            return res ?? new List<HistoryMetricDto>();
        }
        catch
        {
            return new List<HistoryMetricDto>();
        }
    }

    public async Task<List<AlertLogDto>> GetAlertsAsync(int count = 50)
    {
        try
        {
            var res = await _http.GetFromJsonAsync<List<AlertLogDto>>(
                $"api/services/alerts?count={count}", _jsonOptions);
            return res ?? new List<AlertLogDto>();
        }
        catch
        {
            return new List<AlertLogDto>();
        }
    }

    public async Task<bool> CreateServiceAsync(CreateServiceDto dto)
    {
        try
        {
            var response = await _http.PostAsJsonAsync("api/services", dto);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }
}