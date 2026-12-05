using GSBC.ImpactKids.Grpc.Features.Elvanto.ElvantoServices.Models;
using GSBC.ImpactKids.Shared.Contracts.Messages.Requests.Features.Elvanto;
using GSBC.ImpactKids.Shared.Contracts.Messages.Responses.Elvanto;

namespace GSBC.ImpactKids.Grpc.Features.Elvanto.ElvantoServices;

public partial class ElvantoService
{
    private const string ImpactKidsDepartmentName = "Children's Ministry";
    private static readonly string[] ImpactKidsServiceTypes =
    [
        "b4bead2d-2d49-4a39-8991-a81d97c10bf8"
    ];

    // No service-type list: Production serves at whatever is on, Carols Night and conferences
    // included, so every service with someone rostered in the department is on its roster.
    private const string ProductionDepartmentName = "Production Ministry";

    public async Task<ElvantoServicePositionsResponse> GetServicePositions(
        ServicePositionsRequest request,
        CallContext             context = default
    )
    {
        CancellationToken token = context.CancellationToken;

        string    departmentName;
        string[]? serviceTypes;
        DateTime  endDate;
        switch (request.Rosters)
        {
            default:
            case Rosters.ImpactKids:
                departmentName = ImpactKidsDepartmentName;
                serviceTypes = ImpactKidsServiceTypes;
                endDate = DateTime.Now.AddMonths(3);
                break;
            case Rosters.Production:
                departmentName = ProductionDepartmentName;
                serviceTypes = null;
                endDate = DateTime.Now.AddMonths(1).AddDays(7);
                break;
        }

        DateTime startDate = request.StartDate ??= DateTime.Now;
        if (request.EndDate != null)
        {
            endDate = request.EndDate.Value;
        }

        ServicesRequest elvantoRequest = new()
        {
            Start = DateOnly.FromDateTime(startDate),
            End = DateOnly.FromDateTime(endDate.AddDays(1)),
            ServiceTypes = serviceTypes,
            Fields = ["volunteers"]
        };

        ServicesResponse? response = await SendMessage<ServicesRequest, ServicesResponse>(elvantoRequest, token);
        if (response?.Services == null)
        {
            return new ElvantoServicePositionsResponse
            {
                Success = false,
                Error = FailedToRetrieveServices
            };
        }

        List<ElvantoServicePosition> positions = [];
        List<string>                 services  = [];
        foreach (Service service in response.Services.Service)
        {
            if (service.Volunteers?.Plan == null)
                continue;

            foreach (Plan plan in service.Volunteers.Plan.Where(x => x.Positions != null))
            {
                plan.Positions!.Position = plan.Positions.Position
                    .Where(x =>
                        x.Volunteers != null &&
                        x.DepartmentName == departmentName
                    )
                    .ToList();
            }

            // without a service-type filter, only the services this department is actually on
            if (serviceTypes == null && !service.Volunteers.Plan.Any(plan =>
                    plan.Positions?.Position.Any(x => x.Volunteers!.Volunteer.FirstOrDefault()?.Person != null) ?? false))
                continue;

            services.Add(service.Date ?? "N/A");

            foreach (Plan plan in service.Volunteers.Plan)
            {
                if (plan.Positions == null)
                    continue;

                foreach (Position position in plan.Positions.Position)
                {
                    ElvantoServicePosition? displayPosition =
                        positions.FirstOrDefault(x => x.Name == position.PositionName);

                    if (position.Volunteers!.Volunteer[0].Person == null)
                        continue;

                    ElvantoPerson person = position.Volunteers!.Volunteer[0].Person!;

                    if (displayPosition == null)
                    {
                        displayPosition = new ElvantoServicePosition
                        {
                            Name = position.PositionName!,
                            PositionsForService = new Dictionary<string, string>
                            {
                                { service.Date ?? "N/A", $"{person.FirstName?.Replace(" (Jnr)", "") ?? "N/A"}" }
                            }
                        };

                        positions.Add(displayPosition);
                        continue;
                    }

                    displayPosition.PositionsForService[service.Date ?? "N/A"] = $"{person.FirstName?.Replace(" (Jnr)", "") ?? "N/A"}";
                }
            }
        }

        return new ElvantoServicePositionsResponse
        {
            Success = true,

            Services = services,
            Positions = positions
        };
    }
}