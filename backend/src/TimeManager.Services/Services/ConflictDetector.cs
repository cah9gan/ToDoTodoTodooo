using TimeManager.Domain.Enums;

namespace TimeManager.Services.Services;

public interface IConflictCandidate
{
    bool IsAllDay { get; }
    DateTimeOffset? StartAtUtc { get; }
    DateTimeOffset? EndAtUtc { get; }
    TaskItemStatus Status { get; }
}

/// <summary>
/// Вычисляет пересечения по времени между активными задачами со временем.
/// Задачи на весь день, выполненные и отменённые задачи не участвуют в конфликтах.
/// Смежные интервалы (конец первой == начало второй) конфликтом не считаются.
/// </summary>
public static class ConflictDetector
{
    public static bool[] DetectConflicts<T>(IReadOnlyList<T> items)
        where T : IConflictCandidate
    {
        var conflicts = new bool[items.Count];

        var activeTimedIndices = new List<int>(items.Count);
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            if (!item.IsAllDay
                && item.StartAtUtc.HasValue
                && item.EndAtUtc.HasValue
                && !item.Status.IsTerminal())
            {
                activeTimedIndices.Add(i);
            }
        }

        activeTimedIndices.Sort((a, b) =>
            items[a].StartAtUtc!.Value.CompareTo(items[b].StartAtUtc!.Value));

        for (var i = 0; i < activeTimedIndices.Count; i++)
        {
            var idxA = activeTimedIndices[i];
            var startA = items[idxA].StartAtUtc!.Value;
            var endA = items[idxA].EndAtUtc!.Value;

            for (var j = i + 1; j < activeTimedIndices.Count; j++)
            {
                var idxB = activeTimedIndices[j];
                var startB = items[idxB].StartAtUtc!.Value;

                if (startB >= endA)
                {
                    break;
                }

                // startB < endA и (так как отсортировано) startA <= startB < endB => пересечение.
                if (startA < items[idxB].EndAtUtc!.Value)
                {
                    conflicts[idxA] = true;
                    conflicts[idxB] = true;
                }
            }
        }

        return conflicts;
    }
}
