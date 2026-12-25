namespace Kare.BV
{
    internal sealed class VehicleVariant
    {
        internal static readonly VehicleVariant BV = new VehicleVariant();
        internal static readonly VehicleVariant[] All = { BV };
        internal readonly string Key = "T80BV", Display = "T-80BV", Template = "T80B";
        internal readonly int MeshCount = 262, InteriorCount = 99, CompositeCount = 17, JointCount = 302;
        internal readonly float BayX = 1175f, BayZ = 1647.6f;
        internal readonly string TurretPath = "T80B_rig/HULL/TURRET";
        internal static VehicleVariant Find(string id) => id == BV.Key ? BV : null;
    }
}
