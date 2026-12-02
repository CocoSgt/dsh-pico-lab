namespace PicoWorld
{
    /// <summary>
    /// What this world is: its title, the look of the space around the viewer, its chapters in order, and the
    /// faint sentences of the far background. WorldSetup reads Theme and Order when it builds the scene; Lesson
    /// runs the chapters one after another.
    /// Chapter class names are Ch&lt;number&gt;&lt;EnglishName&gt;: the English part becomes the small index line
    /// on the title card ("02  SEASONS"). A class whose name starts with ChIntro is the opening (no title card).
    /// </summary>
    public static class Course
    {
        public const string Title = "__TITLE__";

        /// <summary>The space around the viewer (Core/Theme.cs): Night, Nature, Blueprint, Chalkboard, Ocean. Pick what the subject lives in.</summary>
        public static readonly Theme Theme = Theme.__THEME__;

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
