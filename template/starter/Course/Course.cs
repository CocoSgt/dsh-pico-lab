namespace PicoWorld
{
    /// <summary>
    /// What this world is: its title, its chapters in order, and the faint sentences of the far background.
    /// WorldSetup reads Order when it builds the scene; Lesson runs the chapters one after another.
    /// Chapter class names are Ch&lt;number&gt;&lt;EnglishName&gt;: the English part becomes the small index line
    /// on the title card ("02  PLACE").
    /// </summary>
    public static class Course
    {
        public const string Title = "__TITLE__";

        public static readonly string[] Order = { "Ch0Touch", "Ch1Place" };

        /// <summary>Background rings of faint text (Backdrop). Empty = no rings.</summary>
        public static readonly string[] BackdropLines =
        {
            "__TITLE__",
            "伸手，碰一下",
            "捏住，放到它该去的地方",
        };
    }
}
