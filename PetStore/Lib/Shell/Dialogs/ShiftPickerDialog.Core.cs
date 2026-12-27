using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Shell.Dialogs;

/// <summary>Every call the shift picker (<see cref="ShiftPickerDialog"/>) makes to the POS core. No display code here.</summary>
public sealed class ShiftPickerCore(PostScreen screen)
{
    /// <summary>Shifts still open or paused, on any post.</summary>
    public async Task<IReadOnlyList<Shift>> UnfinishedShiftsAsync()
        => (await screen.Client.Shift.ListShiftsAsync(new ListShiftsRequest { Unfinished = true })).Items;
}
