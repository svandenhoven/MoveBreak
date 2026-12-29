namespace MoveBreak
{
    /// <summary>
    /// One key-frame of the animated figure. Floor poses use the left limbs in profile.
    /// Arm angles are in degrees from "hanging straight down"; 90 = straight out to the side, 180 = straight up.
    /// Left/right are mirrored so symmetric poses use the same numbers.
    /// Feet are planted at FootX (distance from centre) and lifted FootLift pixels; knees are solved automatically.
    /// </summary>
    public readonly struct Pose
    {
        public double HipX { get; init; }
        public double HipDrop { get; init; }
        public double Torso { get; init; }
        public double Head { get; init; }
        public double Shrug { get; init; }
        public double LUpper { get; init; }
        public double LLower { get; init; }
        public double RUpper { get; init; }
        public double RLower { get; init; }
        public double LFootX { get; init; }
        public double LFootLift { get; init; }
        public double RFootX { get; init; }
        public double RFootLift { get; init; }
        internal bool StraightLegs { get; init; }

        public static Pose Make(
            double lu = 8, double ll = 4, double ru = 8, double rl = 4,
            double lf = 18, double lfl = 0, double rf = 18, double rfl = 0,
            double torso = 0, double head = 0, double hipX = 0, double hipDrop = 0, double shrug = 0,
            bool straightLegs = false) =>
            new Pose
            {
                LUpper = lu, LLower = ll, RUpper = ru, RLower = rl,
                LFootX = lf, LFootLift = lfl, RFootX = rf, RFootLift = rfl,
                Torso = torso, Head = head, HipX = hipX, HipDrop = hipDrop, Shrug = shrug,
                StraightLegs = straightLegs
            };

        /// <summary>Hands resting on the hips.</summary>
        public static Pose HandsOnHips(
            double lf = 18, double lfl = 0, double rf = 18, double rfl = 0,
            double torso = 0, double hipX = 0, double hipDrop = 0) =>
            Make(42, -48, 42, -48, lf, lfl, rf, rfl, torso, 0, hipX, hipDrop);

        public static readonly Pose Stand = Make();

        public static Pose Lerp(Pose a, Pose b, double t) => new Pose
        {
            HipX = L(a.HipX, b.HipX, t),
            HipDrop = L(a.HipDrop, b.HipDrop, t),
            Torso = L(a.Torso, b.Torso, t),
            Head = L(a.Head, b.Head, t),
            Shrug = L(a.Shrug, b.Shrug, t),
            LUpper = L(a.LUpper, b.LUpper, t),
            LLower = L(a.LLower, b.LLower, t),
            RUpper = L(a.RUpper, b.RUpper, t),
            RLower = L(a.RLower, b.RLower, t),
            LFootX = L(a.LFootX, b.LFootX, t),
            LFootLift = L(a.LFootLift, b.LFootLift, t),
            RFootX = L(a.RFootX, b.RFootX, t),
            RFootLift = L(a.RFootLift, b.RFootLift, t),
            StraightLegs = a.StraightLegs,
        };

        private static double L(double a, double b, double t) => a + (b - a) * t;
    }
}
