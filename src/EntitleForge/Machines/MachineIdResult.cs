namespace EntitleForge.Machines;

/// <summary>
/// This machine's id, as read by <see cref="MachineIdProvider.GetCurrent"/>.
/// </summary>
/// <param name="Id">The machine id for the product.</param>
/// <param name="Source">Where the raw identifier came from, such as "Windows MachineGuid" or "/etc/machine-id".</param>
/// <param name="IsStable">False when only a fallback (the hostname) was found, which can change when the host is rebuilt.</param>
public sealed record MachineIdResult(MachineId Id, string Source, bool IsStable);
