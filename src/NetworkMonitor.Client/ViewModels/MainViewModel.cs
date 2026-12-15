using System.Collections.ObjectModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using NetworkMonitor.Client.Services;
using NetworkMonitor.Core.DTOs;
using NetworkMonitor.Core.Enums;
using SkiaSharp;

namespace NetworkMonitor.Client.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly ApiClientService _api = new();
    private readonly DispatcherTimer _timer;
    private readonly ObservableCollection<ObservableValue> _chartValues = new();

    // --- 1. HEADER KPI ---
    [ObservableProperty] private int _totalServices;
    [ObservableProperty] private int _onlineCount;
    [ObservableProperty] private int _warningCount;
    [ObservableProperty] private int _offlineCount;
    [ObservableProperty] private double _avgLatency;
    [ObservableProperty] private string _serverConnectionState = "Подключение к серверу...";
    [ObservableProperty] private bool _isRefreshing;

    // --- 2. КАРТОЧКИ СЕРВИСОВ ---
    public ObservableCollection<ServiceCardDto> Services { get; } = new();

    [ObservableProperty]
    private ServiceCardDto? _selectedService;

    // --- 3. АНАЛИТИКА И ГРАФИК LIVECHARTS2 ---
    [ObservableProperty] private int _selectedMinutesWindow = 60;
    [ObservableProperty] private string _chartTitle = "Выберите сервис на карточке для просмотра графика";

    public ISeries[] LatencySeries { get; set; }
    public Axis[] XAxes { get; set; }
    public Axis[] YAxes { get; set; }

    // --- 4. ЖУРНАЛ ИНЦИДЕНТОВ ---
    public ObservableCollection<AlertLogDto> Alerts { get; } = new();

    // --- 5. ФОРМА ДОБАВЛЕНИЯ УЗЛА ---
    [ObservableProperty] private string _newServiceName = "";
    [ObservableProperty] private string _newServiceUrl = "http://localhost:5001/fast";
    [ObservableProperty] private int _newServicePort = 5001;
    [ObservableProperty] private ServiceType _newServiceType = ServiceType.Http;
    [ObservableProperty] private int _newServiceThreshold = 250;
    [ObservableProperty] private string _formStatusMessage = "";

    public Array AvailableServiceTypes => Enum.GetValues(typeof(ServiceType));

    public MainViewModel()
    {
        // Настройка графика LiveCharts2 в стиле Grafana (плавная кривая + градиент)
        LatencySeries = new ISeries[]
        {
            new LineSeries<ObservableValue>
            {
                Name = "Задержка (мс)",
                Values = _chartValues,
                GeometrySize = 6,
                LineSmoothness = 0.65,
                Stroke = new SolidColorPaint(SKColor.Parse("#6366F1"), 3),
                GeometryStroke = new SolidColorPaint(SKColor.Parse("#3B82F6"), 3),
                GeometryFill = new SolidColorPaint(SKColor.Parse("#0F172A")),
                Fill = new LinearGradientPaint(
                    new[] { SKColor.Parse("#556366F1"), SKColor.Parse("#056366F1") },
                    new SKPoint(0.5f, 0),
                    new SKPoint(0.5f, 1))
            }
        };

        XAxes = new Axis[]
        {
            new Axis
            {
                Name = "Последние измерения",
                NamePaint = new SolidColorPaint(SKColor.Parse("#94A3B8")),
                LabelsPaint = new SolidColorPaint(SKColor.Parse("#64748B")),
                SeparatorsPaint = new SolidColorPaint(SKColor.Parse("#1E293B")) { StrokeThickness = 1 }
            }
        };

        YAxes = new Axis[]
        {
            new Axis
            {
                Name = "Отклик (мс)",
                MinLimit = 0,
                NamePaint = new SolidColorPaint(SKColor.Parse("#94A3B8")),
                LabelsPaint = new SolidColorPaint(SKColor.Parse("#94A3B8")),
                SeparatorsPaint = new SolidColorPaint(SKColor.Parse("#334155")) { StrokeThickness = 1 }
            }
        };

        // Таймер живого опроса сервера каждые 3 секунды
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _timer.Tick += async (_, _) => await RefreshAllDataAsync();
        _timer.Start();

        _ = RefreshAllDataAsync();
    }

    partial void OnSelectedServiceChanged(ServiceCardDto? value)
    {
        if (value != null)
        {
            ChartTitle = $"Динамика отклика: {value.Name} ({value.Endpoint}:{value.Port})";
            _ = LoadChartHistoryAsync(value.Id);
        }
    }

    [RelayCommand]
    public async Task RefreshAllDataAsync()
    {
        if (IsRefreshing) return;
        IsRefreshing = true;

        try
        {
            var dashboard = await _api.GetDashboardAsync();
            if (dashboard == null)
            {
                ServerConnectionState = "🔴 Сервер мониторинга недоступен (Запустите NetworkMonitor.Server)";
                return;
            }

            ServerConnectionState = $"🟢 В сети | Последняя синхронизация: {DateTime.Now:HH:mm:ss}";

            // Обновляем KPI
            TotalServices = dashboard.TotalServices;
            OnlineCount = dashboard.OnlineCount;
            WarningCount = dashboard.WarningCount;
            OfflineCount = dashboard.OfflineCount;
            AvgLatency = dashboard.AvgNetworkLatencyMs;

            // Обновляем карточки сервисов с сохранением выбранного элемента
            int? prevSelectedId = SelectedService?.Id;
            Services.Clear();
            foreach (var s in dashboard.Services)
            {
                Services.Add(s);
            }

            if (prevSelectedId.HasValue)
                SelectedService = Services.FirstOrDefault(x => x.Id == prevSelectedId.Value);
            else if (Services.Count > 0 && SelectedService == null)
                SelectedService = Services[0];

            // Подгружаем историю для выбранного сервиса
            if (SelectedService != null)
            {
                await LoadChartHistoryAsync(SelectedService.Id);
            }

            // Подгружаем журнал алертов
            var alertsList = await _api.GetAlertsAsync(40);
            Alerts.Clear();
            foreach (var a in alertsList)
            {
                Alerts.Add(a);
            }
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    private async Task LoadChartHistoryAsync(int serviceId)
    {
        var history = await _api.GetServiceHistoryAsync(serviceId, SelectedMinutesWindow);
        _chartValues.Clear();

        // Берем последние 30 точек для красивого отображения на графике
        foreach (var item in history.TakeLast(30))
        {
            _chartValues.Add(new ObservableValue(item.ResponseTimeMs));
        }
    }

    [RelayCommand]
    private async Task SetTimeWindowAsync(string minutesStr)
    {
        if (int.TryParse(minutesStr, out int mins))
        {
            SelectedMinutesWindow = mins;
            if (SelectedService != null)
            {
                await LoadChartHistoryAsync(SelectedService.Id);
            }
        }
    }

    [RelayCommand]
    private async Task AddNewServiceAsync()
    {
        if (string.IsNullOrWhiteSpace(NewServiceName) || string.IsNullOrWhiteSpace(NewServiceUrl))
        {
            FormStatusMessage = "⚠️ Заполните имя и адрес узла!";
            return;
        }

        var dto = new CreateServiceDto
        {
            Name = NewServiceName,
            HostUrl = NewServiceUrl,
            Port = NewServicePort,
            Type = NewServiceType,
            LatencyThresholdMs = NewServiceThreshold,
            CheckIntervalSec = 3,
            TimeoutMs = 2000
        };

        bool ok = await _api.CreateServiceAsync(dto);
        if (ok)
        {
            FormStatusMessage = "✅ Узел успешно добавлен в мониторинг!";
            NewServiceName = "";
            await RefreshAllDataAsync();
        }
        else
        {
            FormStatusMessage = "❌ Ошибка сохранения. Проверьте подключение к серверу.";
        }
    }
}