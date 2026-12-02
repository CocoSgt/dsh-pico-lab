namespace PicoWorld
{
    /// <summary>
    /// What this world is: its title, the look of the space around the viewer, its chapters in order, and the
    /// faint sentences of the far background. WorldSetup reads Look and Order when it builds the scene; Lesson
    /// runs the chapters one after another.
    /// Chapter class names are Ch&lt;number&gt;&lt;EnglishName&gt;: the English part becomes the small index line
    /// on the title card ("02  SEASONS"). A class whose name starts with ChIntro is the opening (no title card).
    /// </summary>
    public static class Course
    {
        public const string Title = "__TITLE__";

        /// <summary>
        /// The background, designed for this lesson (ART.md §6.1): think of the place this subject lives in, then
        /// tune sky, light, fog and motes here, e.g. <c>Look.Of(Theme.Nature).With(l => { l.horizon = …; l.motes = Motes.None; })</c>,
        /// and build the far layer in a Scenery class next to this file (Vista.cs has the blocks). The line below
        /// is only a ready-made starting point guessed from the title: change it to fit this lesson.
        /// </summary>
        public static readonly Look Look = Look.Of(Theme.__THEME__);

        /// <summary>
        /// Only the opening so far. The chapters of the lesson itself go after it, straight into the subject:
        /// no chapter that teaches how to use the headset or the hands.
        /// </summary>
        public static readonly string[] Order = { "ChIntro" };

        /// <summary>Background lines (Backdrop): words of the subject, seen from far away. Empty = none.</summary>
        public static readonly string[] BackdropLines =
        {
            "__TITLE__",
        };
    }
}
