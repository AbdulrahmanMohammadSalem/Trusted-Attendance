namespace Trusted_Attendance.Models;

internal static class Globals {
    // GATT layout (protocol version 1, see BlePayloadProtocol):
    //   HostService
    //     ├─ StudentNameChar      Write  – student name, written in ≤ 20-byte chunks
    //     ├─ SessionInfoChar      Read   – fixed 16-byte record: ids, "already joined" flag, name length + checksum
    //     └─ SessionNameChunkChar Read   – session name, served as ≤ 20-byte chunks (round-robin per client)
    //
    // The service UUID was changed together with the layout on purpose: devices still running the previous app
    // version neither see nor half-connect to hosts using this protocol (and vice versa).
    internal static readonly Guid HostServiceGuid = Guid.Parse("441BF6EC-F273-473D-A28D-BFD3AD2CB773");
    internal static readonly Guid StudentNameCharGuid = Guid.Parse("91DD0A71-6A85-4CB1-A934-56B7D1520750");
    internal static readonly Guid SessionInfoCharGuid = Guid.Parse("008A84A8-0B2F-4B08-8395-1292B0381D11");
    internal static readonly Guid SessionNameChunkCharGuid = Guid.Parse("8CD8F580-F1A8-4AC7-947D-342FE1760293");

    internal const string StudentNamePreferencesKey = "STD_NAME";
    internal const string LastOpenedSessionHistoryViewPreferenceKey = "LST_SSN_VU";
    internal const string PasswordPreferenceKey = "ADD_STD_PW";
}
