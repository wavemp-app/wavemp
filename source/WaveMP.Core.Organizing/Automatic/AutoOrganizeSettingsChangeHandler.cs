using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Handlers;

namespace WaveMP.Core.Organizing.Automatic;

/// <summary>
/// Wakes the worker of automatic organizing when the setting is switched on, so songs that waited meanwhile move.
/// </summary>
internal sealed class AutoOrganizeSettingsChangeHandler(AutoOrganizeSignal signal)
    : ISettingsChangeHandler<OrganizingSettings>
{
    public ValueTask OnSettingsChangedAsync(
        OrganizingSettings previous,
        OrganizingSettings current,
        CancellationToken cancellationToken)
    {
        if (current.AutomaticOrganizing && !previous.AutomaticOrganizing)
        {
            signal.Notify();
        }

        return ValueTask.CompletedTask;
    }
}
