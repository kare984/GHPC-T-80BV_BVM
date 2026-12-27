namespace Kare.BV
{
    internal sealed class VehicleVariant
    {
        internal static readonly VehicleVariant BV = new VehicleVariant(false);
        internal static readonly VehicleVariant BVM = new VehicleVariant(true);
        internal static readonly VehicleVariant BVRM = new VehicleVariant(true, true);
        internal static readonly VehicleVariant[] All = { BV, BVM, BVRM };
        internal readonly bool Modern, Remote;
        internal readonly string Key, Display, Template = "T80B", Reactive;
        internal readonly int MeshCount, InteriorCount, CompositeCount, JointCount, InsertCount;
        internal readonly float BayX, BayZ;
        internal readonly string TurretPath = "T80B_rig/HULL/TURRET";
        VehicleVariant(bool modern, bool remote = false)
        {
            Modern = modern;
            Remote = remote;
            Key = remote ? "T80BVRM" : modern ? "T80BVM" : "T80BV";
            Display = remote ? "T-80BVRM" : modern ? "T-80BVM" : "T-80BV";
            MeshCount = remote ? 172 : modern ? 255 : 262;
            InteriorCount = remote ? 101 : modern ? 97 : 99;
            CompositeCount = modern ? 24 : 17;
            JointCount = remote ? 334 : modern ? 359 : 302;
            InsertCount = remote ? 34 : modern ? 102 : 120;
            Reactive = modern ? "relikt" : "kontakt";
            BayX = remote ? 1178.36f : modern ? 1176.68f : 1175f;
            BayZ = remote ? 1633.20f : modern ? 1640.4f : 1647.6f;
        }
        internal static VehicleVariant Find(string id) => id == BV.Key ? BV : id == BVM.Key ? BVM : id == BVRM.Key ? BVRM : null;
    }
}
