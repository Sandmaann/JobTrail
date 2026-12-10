using Cronos;
using Microsoft.Extensions.Options;

namespace JobTrail.Worker.Scheduling;

internal sealed class WorkerOptionsValidator : IValidateOptions<WorkerOptions>
{
    public ValidateOptionsResult Validate(string? name, WorkerOptions options)
    {
        var errors = new List<string>();
        foreach (var (jobName, schedule) in options.Jobs)
        {
            if (!schedule.Enabled)
            {
                continue;
            }

            if (!CronExpression.TryParse(schedule.Cron, CronFormat.Standard, out _))
            {
                errors.Add($"Worker:Jobs:{jobName}:Cron '{schedule.Cron}' is not a valid cron expression.");
            }
        }

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}
