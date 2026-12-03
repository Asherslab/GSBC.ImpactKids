using GSBC.ImpactKids.Shared.Contracts.Entities.Features.Scheduling;
using GSBC.ImpactKids.WASM.Utilities;
using Microsoft.AspNetCore.Components;
using MudBlazor.Utilities;

namespace GSBC.ImpactKids.WASM.Features.Calendar.Components;

/**
 * A month calendar showing services, where clicking a service selects it.
 */
public partial class ServiceCalendarPicker : ComponentBase, IDisposable
{
    [Parameter, EditorRequired]
    public IEnumerable<Service> Services { get; set; } = [];

    [Parameter]
    public Service? Value { get; set; }

    [Parameter]
    public EventCallback<Service?> ValueChanged { get; set; }

    /**
     * Services shown on the calendar but not selectable,
     * e.g. ones already added.
     */
    [Parameter]
    public Func<Service, bool>? Disabled { get; set; }

    [Parameter]
    public string? DisabledReason { get; set; }

    [Parameter]
    public string? HelperText { get; set; }

    private DateTime  _month;
    private bool      _monthChosen;
    private IDisposable? _serviceTypesSubscription;

    protected override async Task OnInitializedAsync()
    {
        _serviceTypesSubscription = ServiceTypesStore.Subscribe(_ => InvokeAsync(StateHasChanged));
        await ServiceTypesStore.RefreshAll();
    }

    protected override void OnParametersSet()
    {
        // Pick the opening month once there are services to pick from,
        // then leave the month alone so navigating isn't undone by a re-render.
        if (_monthChosen)
            return;

        List<Service> services = Services.ToList();
        if (services.Count == 0)
        {
            _month = FirstOfMonth(DateTime.Today);
            return;
        }

        List<Service> selectable = services.Where(x => !IsDisabled(x)).ToList();

        _monthChosen = true;
        _month       = FirstOfMonth(InitialDate(selectable.Count > 0 ? selectable : services));
    }

    // the next upcoming service, or the latest one if they're all in the past
    private DateTime InitialDate(List<Service> services)
    {
        if (Value != null)
            return Value.LocalDate;

        Service? upcoming = services
            .Where(x => x.LocalDate.Date >= DateTime.Today)
            .MinBy(x => x.LocalDate);

        return (upcoming ?? services.MaxBy(x => x.LocalDate))!.LocalDate;
    }

    private static DateTime FirstOfMonth(DateTime date) => new(date.Year, date.Month, 1);

    private void ChangeMonth(int months)
    {
        _monthChosen = true;
        _month       = _month.AddMonths(months);
    }

    // whole weeks, Sunday first, covering the month
    private IEnumerable<DateTime> Days
    {
        get
        {
            DateTime start = _month.AddDays(-(int)_month.DayOfWeek);
            DateTime last  = _month.AddMonths(1).AddDays(-1);
            DateTime end   = last.AddDays(6 - (int)last.DayOfWeek);

            for (DateTime day = start; day <= end; day = day.AddDays(1))
                yield return day;
        }
    }

    private IEnumerable<Service> ServicesOn(DateTime day) => Services
        .Where(x => x.LocalDate.Date == day.Date)
        .OrderBy(x => x.LocalDate);

    private bool IsDisabled(Service service) => Disabled?.Invoke(service) ?? false;

    private async Task Select(Service service)
    {
        if (IsDisabled(service))
            return;

        Value = Value?.Id == service.Id ? null : service;
        await ValueChanged.InvokeAsync(Value);
    }

    private ServiceType? TypeOf(Service service) => service.ServiceTypeId == null
        ? null
        : ServiceTypesStore.GetState().Entities.Data?.FirstOrDefault(x => x.Id == service.ServiceTypeId);

    private string ServiceName(Service service) =>
        service.Name ?? TypeOf(service)?.Label ?? "Service";

    private string ServiceTitle(Service service, bool disabled)
    {
        string title = $"{ServiceName(service)} · {service.LocalDate:ddd dd/MM h:mm tt}";
        return disabled && DisabledReason != null
            ? $"{title} ({DisabledReason})"
            : title;
    }

    private string ServiceStyle(Service service)
    {
        string background = TypeOf(service)?.Color ?? ServiceType.ColorBackup;
        return $"background-color: {background}; color: {ContrastColor.GetAccessibleTextHex(background)}";
    }

    private string ServiceClass(Service service, bool disabled) => CssBuilder.Default("service")
        .AddClass("selected", Value?.Id == service.Id)
        .AddClass("disabled", disabled)
        .Build();

    private string DayClass(DateTime day) => CssBuilder.Default("day")
        .AddClass("out-of-month", day.Month != _month.Month)
        .AddClass("today", day.Date == DateTime.Today)
        .Build();

    public void Dispose() => _serviceTypesSubscription?.Dispose();
}
