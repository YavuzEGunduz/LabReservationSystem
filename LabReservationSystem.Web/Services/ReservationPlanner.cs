using LabReservationSystem.Web.Models;
using LabReservationSystem.Web.ViewModels;
using Google.OrTools.Sat;

namespace LabReservationSystem.Web.Services;

public class ReservationPlanner
{
    public PlanResult CreateFirstComePlan(
        List<Reservation> requests,
        List<Reservation> approvedReservations,
        int capacity,
        List<Reservation>? userApprovedReservations = null)
    {
        var orderedRequests = requests.OrderBy(request => request.CreatedAt).ToList();
        return CreateGreedyPlan("İlk Gelen Alır", orderedRequests, approvedReservations, capacity, userApprovedReservations ?? approvedReservations);
    }

    public PlanResult CreatePriorityPlan(
        List<Reservation> requests,
        List<Reservation> approvedReservations,
        int capacity,
        List<Reservation>? userApprovedReservations = null)
    {
        var orderedRequests = requests
            .OrderByDescending(IsCritical)
            .ThenByDescending(HasCompensation)
            .ThenByDescending(request => request.PriorityScore)
            .ThenBy(request => request.Deadline ?? DateTime.MaxValue)
            .ThenBy(request => request.CreatedAt)
            .ToList();

        return CreateGreedyPlan("Öncelik Sıralaması", orderedRequests, approvedReservations, capacity, userApprovedReservations ?? approvedReservations);
    }

    public PlanResult CreateOrToolsPlan(
        List<Reservation> requests,
        List<Reservation> approvedReservations,
        int capacity,
        List<Reservation>? userApprovedReservations = null)
    {
        if (requests.Count == 0 || capacity <= 0)
        {
            return CreateResult("OR-Tools", requests.Count, new List<Reservation>());
        }

        var model = new CpModel();
        var variables = requests.ToDictionary(request => request.Id, request => model.NewBoolVar($"request_{request.Id}"));
        var slots = requests.SelectMany(GetSlots).Distinct().OrderBy(slot => slot).ToList();

        foreach (var slot in slots)
        {
            var slotRequests = requests
                .Where(request => request.StartTime <= slot && request.EndTime > slot)
                .ToList();

            var slotVariables = slotRequests.Select(request => variables[request.Id]).ToList();
            var requestedUnits = slotRequests.Select(request => (long)request.RequestedUnitCount).ToList();

            var approvedUnitCount = approvedReservations
                .Where(reservation => reservation.StartTime <= slot && reservation.EndTime > slot)
                .Sum(reservation => reservation.RequestedUnitCount);

            var remainingCapacity = Math.Max(0, capacity - approvedUnitCount);

            model.Add(LinearExpr.WeightedSum(slotVariables, requestedUnits) <= remainingCapacity);
        }

        foreach (var userRequests in requests.GroupBy(request => request.UserId))
        {
            var userSlots = userRequests.SelectMany(GetSlots).Distinct();

            foreach (var slot in userSlots)
            {
                var overlappingRequests = userRequests
                    .Where(request => request.StartTime <= slot && request.EndTime > slot)
                    .ToList();

                var overlappingVariables = overlappingRequests
                    .Select(request => variables[request.Id])
                    .ToList();

                var hasApprovedConflict = (userApprovedReservations ?? approvedReservations).Any(reservation =>
                    reservation.UserId == userRequests.Key &&
                    reservation.StartTime <= slot &&
                    reservation.EndTime > slot);

                model.Add(LinearExpr.Sum(overlappingVariables) <= (hasApprovedConflict ? 0 : 1));
            }
        }

        var normalWeights = requests.ToDictionary(
            request => request.Id,
            request => Math.Max(1L, (long)Math.Round(request.PriorityScore * 100m) + 1));

        var normalTotal = normalWeights.Values.Sum();
        var compensationWeight = normalTotal + 1;
        var criticalWeight = compensationWeight * (requests.Count + 1L);

        var objectiveWeights = requests.Select(request =>
        {
            var weight = normalWeights[request.Id];

            if (HasCompensation(request))
            {
                weight += compensationWeight;
            }

            if (IsCritical(request))
            {
                weight += criticalWeight;
            }

            return weight;
        }).ToList();

        model.Maximize(LinearExpr.WeightedSum(requests.Select(request => variables[request.Id]), objectiveWeights));

        var solver = new CpSolver
        {
            StringParameters = "max_time_in_seconds:5"
        };

        var status = solver.Solve(model);

        if (status != CpSolverStatus.Optimal && status != CpSolverStatus.Feasible)
        {
            return CreateResult("OR-Tools", requests.Count, new List<Reservation>());
        }

        var selectedRequests = requests
            .Where(request => solver.Value(variables[request.Id]) == 1)
            .ToList();

        return CreateResult("OR-Tools", requests.Count, selectedRequests);
    }

    private PlanResult CreateGreedyPlan(
        string name,
        List<Reservation> requests,
        List<Reservation> approvedReservations,
        int capacity,
        List<Reservation> userApprovedReservations)
    {
        var usedCapacity = new Dictionary<DateTime, int>();
        var selectedRequests = new List<Reservation>();

        foreach (var approvedReservation in approvedReservations)
        {
            Reserve(approvedReservation, usedCapacity);
        }

        foreach (var request in requests)
        {
            var hasUserConflict = userApprovedReservations.Concat(selectedRequests).Any(reservation =>
                reservation.UserId == request.UserId &&
                reservation.StartTime < request.EndTime &&
                reservation.EndTime > request.StartTime);

            if (hasUserConflict)
            {
                continue;
            }

            if (!Fits(request, capacity, usedCapacity))
            {
                continue;
            }

            selectedRequests.Add(request);
            Reserve(request, usedCapacity);
        }

        return CreateResult(name, requests.Count, selectedRequests);
    }

    private bool Fits(Reservation request, int capacity, Dictionary<DateTime, int> usedCapacity)
    {
        return GetSlots(request).All(slot => usedCapacity.GetValueOrDefault(slot) + request.RequestedUnitCount <= capacity);
    }

    private void Reserve(Reservation request, Dictionary<DateTime, int> usedCapacity)
    {
        foreach (var slot in GetSlots(request))
        {
            usedCapacity[slot] = usedCapacity.GetValueOrDefault(slot) + request.RequestedUnitCount;
        }
    }

    private IEnumerable<DateTime> GetSlots(Reservation request)
    {
        for (var slot = request.StartTime; slot < request.EndTime; slot = slot.AddMinutes(30))
        {
            yield return slot;
        }
    }

    private PlanResult CreateResult(string name, int requestCount, List<Reservation> selectedRequests)
    {
        return new PlanResult
        {
            Name = name,
            SelectedIds = selectedRequests.Select(request => request.Id).ToList(),
            AcceptedCount = selectedRequests.Count,
            AcceptanceRate = requestCount == 0 ? 0 : decimal.Round(selectedRequests.Count * 100m / requestCount, 2),
            TotalScore = selectedRequests.Sum(request => request.PriorityScore),
            UsedDeviceHours = selectedRequests.Sum(request => request.RequestedUnitCount * (decimal)(request.EndTime - request.StartTime).TotalHours)
        };
    }

    private bool IsCritical(Reservation request)
    {
        return request.Deadline.HasValue && (request.Deadline.Value.Date - DateTime.Today).Days <= 1;
    }

    private bool HasCompensation(Reservation request)
    {
        return request.CompensationSourceReservationId.HasValue;
    }
}
