using System;
using System.Collections.Generic;
using System.Linq;
using static MoveBreak.Pose;

namespace MoveBreak
{
    /// <summary>Each exercise has one type. Settings can combine several types.</summary>
    [Flags]
    public enum ExerciseType
    {
        None = 0,
        Desktop = 1,
        Standing = 2,
        Training = 4
    }

    public sealed class Exercise
    {
        public Exercise(string name, string instructions, int seconds, double cycleSeconds, Pose[] frames,
                        bool loop = true, bool smooth = true, ExerciseType type = ExerciseType.Standing)
        {
            Type = type;
            Name = name;
            Instructions = instructions;
            Seconds = seconds;
            CycleSeconds = cycleSeconds;
            Frames = frames;
            Loop = loop;
            Smooth = smooth;
        }

        /// <summary>The setting in which the coach demonstrates this move.</summary>
        public ExerciseType Type { get; }
        public string Name { get; }
        public string Instructions { get; }
        public int Seconds { get; }
        /// <summary>Duration of one full animation cycle through all frames.</summary>
        public double CycleSeconds { get; }
        public Pose[] Frames { get; }
        /// <summary>True: last frame blends back into the first. False: jumps (used for full circles).</summary>
        public bool Loop { get; }
        /// <summary>Ease in/out between frames (false = constant speed).</summary>
        public bool Smooth { get; }

        public Exercise WithSeconds(int seconds) =>
            new Exercise(Name, Instructions, seconds, CycleSeconds, Frames, Loop, Smooth, Type);
    }

    public sealed class Routine
    {
        public Routine(string name, string description, string accent, params Exercise[] exercises)
        {
            if (exercises.Length == 0 || exercises.Any(e => e.Type != exercises[0].Type))
                throw new ArgumentException("A routine needs exercises of one type.", nameof(exercises));

            Name = name;
            Description = description;
            Accent = accent;
            Exercises = exercises;
        }

        public string Name { get; }
        public string Description { get; }
        public string Accent { get; }
        public IReadOnlyList<Exercise> Exercises { get; }
        /// <summary>All moves in a break use the same setup.</summary>
        public ExerciseType Type => Exercises[0].Type;
        public int TotalSeconds => Exercises.Sum(e => e.Seconds);

        public Routine WithBreakSettings(int durationMinutes, int exerciseCount, int offset = 0)
        {
            if (durationMinutes < 1 || durationMinutes > 5)
                throw new ArgumentOutOfRangeException(nameof(durationMinutes));
            if (exerciseCount < 1 || exerciseCount > 4 || exerciseCount > Exercises.Count)
                throw new ArgumentOutOfRangeException(nameof(exerciseCount));

            int totalSeconds = durationMinutes * 60;
            var exercises = Enumerable.Range(0, exerciseCount)
                .Select(i => Exercises[(offset + i) % Exercises.Count].WithSeconds(totalSeconds / exerciseCount))
                .ToArray();
            return new Routine(Name, Description, Accent, exercises);
        }
    }

    public static class ExerciseLibrary
    {
        // ---- Individual moves -------------------------------------------------------------

        public static readonly Exercise ReachForTheSky = new(
            "Reach for the sky",
            "Stand tall. Breathe in as you sweep both arms overhead and rise onto your toes. Breathe out as you lower slowly.",
            45, 4.0,
            new[] { Stand, Make(158, 164, 158, 164, lfl: 9, rfl: 9, hipDrop: -9) });

        public static readonly Exercise SideBends = new(
            "Side bends",
            "Arms overhead, feet hip-width apart. Lean gently to one side, feel the stretch along your ribs, then switch.",
            45, 7.0,
            new[]
            {
                Make(160, 164, 160, 164),
                Make(172, 168, 140, 136, torso: 20, hipX: -6, hipDrop: 2),
                Make(160, 164, 160, 164),
                Make(140, 136, 172, 168, torso: -20, hipX: 6, hipDrop: 2),
            });

        public static readonly Exercise ArmCircles = new(
            "Big arm circles",
            "Arms long, draw big slow circles. Halfway through, reverse direction. Keep your shoulders away from your ears.",
            40, 3.2,
            new[]
            {
                Make(0, 0, 0, 0), Make(90, 90, 90, 90), Make(180, 180, 180, 180),
                Make(270, 270, 270, 270), Make(360, 360, 360, 360),
            },
            loop: false, smooth: false);

        public static readonly Exercise ShoulderShrugs = new(
            "Shoulder shrugs",
            "Lift your shoulders up towards your ears, hold a beat, then let them drop heavily. Release the desk tension.",
            40, 2.6,
            new[] { Stand, Make(5, 2, 5, 2, shrug: 10) });

        public static readonly Exercise NeckTilts = new(
            "Neck tilts",
            "Slowly tilt your ear towards your shoulder, hold for a breath, come back to centre and switch sides. No forcing.",
            45, 8.0,
            new[] { Stand, Make(head: 28), Stand, Make(head: -28) });

        public static readonly Exercise Squats = new(
            "Chair squats",
            "Feet a little wider than hips. Sit back as if onto a chair, arms out for balance, then push through your heels to stand.",
            45, 3.6,
            new[]
            {
                Make(20, 14, 20, 14, lf: 30, rf: 30),
                Make(85, 88, 85, 88, lf: 32, rf: 32, hipDrop: 32),
            });

        public static readonly Exercise CalfRaises = new(
            "Calf raises",
            "Hands on hips. Rise up onto the balls of your feet, pause at the top, lower slowly. Great for circulation.",
            45, 2.6,
            new[] { HandsOnHips(), HandsOnHips(lfl: 12, rfl: 12, hipDrop: -12) });

        public static readonly Exercise StarSteps = new(
            "Star steps",
            "Low-impact jumping jacks: step one foot out while sweeping your arms up into a star, return, then switch sides.",
            45, 3.2,
            new[]
            {
                Stand,
                Make(150, 155, 150, 155, rf: 50, hipDrop: 8),
                Stand,
                Make(150, 155, 150, 155, lf: 50, hipDrop: 8),
            });

        public static readonly Exercise SideLegRaises = new(
            "Side leg raises",
            "Hands on hips, stand tall. Lift one leg out to the side with control, lower it, then switch. Hold the desk if needed.",
            50, 5.0,
            new[]
            {
                HandsOnHips(),
                HandsOnHips(rf: 62, rfl: 26, torso: -6, hipX: -4),
                HandsOnHips(),
                HandsOnHips(lf: 62, lfl: 26, torso: 6, hipX: 4),
            });

        public static readonly Exercise HipCircles = new(
            "Hip circles",
            "Hands on hips, knees soft. Draw slow circles with your hips. After a few rounds, switch direction.",
            40, 4.0,
            new[]
            {
                HandsOnHips(22, 0, 22, 0, torso: -4, hipX: 12, hipDrop: 3),
                HandsOnHips(22, 0, 22, 0, hipDrop: 0),
                HandsOnHips(22, 0, 22, 0, torso: 4, hipX: -12, hipDrop: 3),
                HandsOnHips(22, 0, 22, 0, hipDrop: 5),
            });

        public static readonly Exercise GoalPostPress = new(
            "Goal-post press",
            "Elbows at shoulder height, hands up like a goal post. Squeeze your shoulder blades, then press your arms overhead.",
            40, 3.6,
            new[] { Make(95, 178, 95, 178), Make(150, 158, 150, 158) });

        private static readonly Exercise March = new(
            "March in place",
            "Stand behind your desk. Lift one knee at a time, keeping your torso tall. Use the desk for balance if needed.",
            45, 2.4,
            [HandsOnHips(), HandsOnHips(lfl: 32), HandsOnHips(), HandsOnHips(rfl: 32)]);

        private static readonly Exercise ElbowCurls = new(
            "Standing curls",
            "Stand tall with elbows close to your sides. Bring your hands towards your shoulders, then lower slowly.",
            45, 3.2, [Stand, Make(10, 188, 10, 188)]);

        private static readonly Exercise SeatedReach = new(
            "Seated reaches",
            "Sit tall with feet flat. Reach one arm overhead, lower it gently, then switch arms.",
            45, 5, [Stand, Make(160, 170), Stand, Make(ru: 160, rl: 170)], type: ExerciseType.Desktop);

        private static readonly Exercise SeatedMarch = new(
            "Seated march",
            "Sit upright in a stable chair. Lift one knee a little, lower your foot and alternate sides.",
            45, 3, [Stand, Make(lfl: 16), Stand, Make(rfl: 16)], type: ExerciseType.Desktop);

        private static readonly Exercise SeatedBends = new(
            "Seated side bends",
            "Keep both hips on the seat. Reach over your head and bend gently to the opposite side. Switch sides.",
            45, 7, [Stand, Make(170, 195, torso: 15), Stand, Make(ru: 170, rl: 195, torso: -15)],
            type: ExerciseType.Desktop);

        private static readonly Exercise SeatedHeels = new(
            "Seated heel lifts",
            "Sit with your feet flat. Keep your toes on the floor as you lift both heels, then lower them slowly.",
            45, 3, [Stand, Make(lfl: 9, rfl: 9)], type: ExerciseType.Desktop);

        // Side view: the head points right, with the feet to the left of centre.
        private static readonly Pose OnBack = Make(-78, -78, lf: 70, torso: 90, hipDrop: 80);
        private static readonly Pose HighPlank = Make(0, 0, lf: 94, torso: 65, hipDrop: 52, straightLegs: true);

        private static readonly Exercise SitUps = new(
            "Sit-ups",
            "Lie on your back with knees bent and feet planted. Reach towards your knees as you sit up. Lower slowly.",
            45, 5, [Make(-110, -110, lf: 70, torso: 90, hipDrop: 80),
                    Make(-78, -78, lf: 70, torso: 15, hipDrop: 80)], type: ExerciseType.Training);

        private static readonly Exercise Plank = new(
            "Forearm plank",
            "Rest on forearms and toes, elbows under shoulders. Keep your body straight and breathe. Rest whenever needed.",
            45, 4, [Make(0, 90, lf: 100, torso: 76, hipDrop: 76, straightLegs: true)], type: ExerciseType.Training);

        private static readonly Exercise Bridges = new(
            "Glute bridges",
            "Lie on your back, knees bent and feet flat. Press through your heels to raise your hips, then lower gently.",
            45, 4, [OnBack, Make(-75, -75, lf: 70, torso: 116, hipDrop: 52)], type: ExerciseType.Training);

        private static readonly Exercise PushUps = new(
            "Push-ups",
            "Start on hands and toes. Keep your body straight, bend your elbows to lower your chest, then press back up.",
            45, 4, [HighPlank, Make(-55, 69, lf: 94, torso: 77, hipDrop: 78, straightLegs: true)],
            type: ExerciseType.Training);

        public static readonly Exercise Celebrate = new(
            "Celebrate",
            "",
            10, 1.2,
            new[] { Make(145, 150, 145, 150), Make(155, 165, 155, 165, lfl: 6, rfl: 6, hipDrop: -6) });

        // ---- Routines --------------------------------------------------------------------

        public static readonly IReadOnlyList<Routine> Routines = new[]
        {
            new Routine("Energy boost",
                "A quick full-body wake-up to get your heart rate up a little.",
                "#FF8A5B",
                StarSteps, Squats, ArmCircles, CalfRaises),

            new Routine("Desk unwind",
                "Melt the tension out of your neck, shoulders and back.",
                "#5EEAD4",
                NeckTilts, ShoulderShrugs, SideBends, ReachForTheSky),

            new Routine("Posture reset",
                "Open up your chest and undo the forward hunch.",
                "#A78BFA",
                GoalPostPress, ArmCircles, HipCircles, ReachForTheSky),

            new Routine("Leg wake-up",
                "Get the blood flowing to legs that have been sitting too long.",
                "#FBBF24",
                SideLegRaises, Squats, CalfRaises, HipCircles),

            new Routine("Desk march", "Move in place while standing behind your desk.",
                "#60A5FA", March, ElbowCurls, CalfRaises, ShoulderShrugs),

            new Routine("Seated reset", "Stay seated in a stable chair with space to reach.",
                "#5EEAD4", SeatedReach, SeatedMarch, SeatedBends, SeatedHeels),

            new Routine("Floor training", "Clear some floor space and use a mat if you like.",
                "#FF8A5B", SitUps, Bridges, Plank, PushUps),
        };

        /// <summary>Distinct selectable exercises, excluding the completion animation.</summary>
        public static readonly IReadOnlyList<Exercise> Catalog =
            Routines.SelectMany(r => r.Exercises).Distinct().OrderBy(e => e.Name).ToArray();

        internal static Routine GetRoutine(ExerciseType types, int index, int minutes, int count)
        {
            var available = Routines.Where(r => types.HasFlag(r.Type)).ToArray();
            if (available.Length == 0)
                throw new ArgumentException("Select at least one exercise type.", nameof(types));

            var routine = available[index % available.Length];
            int offset = count < routine.Exercises.Count ? index / available.Length % routine.Exercises.Count : 0;
            return routine.WithBreakSettings(minutes, count, offset);
        }
    }
}
