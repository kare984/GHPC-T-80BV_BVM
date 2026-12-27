namespace Kare.BV
{
    internal sealed class VehicleVariant
    {
        internal static readonly VehicleVariant BV = new VehicleVariant(false);
        internal static readonly VehicleVariant BVM = new VehicleVariant(true);
        internal static readonly VehicleVariant[] All = { BV, BVM };
        internal readonly bool Modern;
        internal readonly string Key, Display, Template = "T80B", Reactive;
        internal readonly int MeshCount, InteriorCount, CompositeCount, JointCount, InsertCount;
        internal readonly float BayX, BayZ;
        internal readonly string TurretPath = "T80B_rig/HULL/TURRET";
        VehicleVariant(bool modern)
        {
            Modern = modern;
            Key = modern ? "T80BVM" : "T80BV";
            Display = modern ? "T-80BVM" : "T-80BV";
            MeshCount = modern ? 255 : 262;
            InteriorCount = modern ? 97 : 99;
            CompositeCount = modern ? 24 : 17;
            JointCount = modern ? 359 : 302;
            InsertCount = modern ? 102 : 120;
            Reactive = modern ? "relikt" : "kontakt";
            BayX = modern ? 1176.68f : 1175f;
            BayZ = modern ? 1640.4f : 1647.6f;
        }
        internal static VehicleVariant Find(string id) => id == BV.Key ? BV : id == BVM.Key ? BVM : null;
    }
}
