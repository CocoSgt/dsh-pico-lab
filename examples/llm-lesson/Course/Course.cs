namespace PicoWorld
{
    /// <summary>《走进大模型》: an opening and eleven chapters, from the corpus to the whole machine.</summary>
    public static class Course
    {
        public const string Title = "走进大模型";

        /// <summary>The background (Core/Theme.cs, ART.md §6.1). Being inside language: the night sky of far sentences.</summary>
        public static readonly Look Look = Look.Night;

        public static readonly string[] Order =
        {
            "ChIntro",   // the opening: a prelude, no title card, not numbered
            "Ch0Corpus", "Ch1Tokens", "Ch2Embeddings", "Ch3Directions", "Ch4Position", "Ch5Attention",
            "Ch6Layers", "Ch7Output", "Ch8Generation", "Ch9Training", "Ch10Machine",
        };

        /// <summary>The far rings of the background are the corpus chapter 0 already shows.</summary>
        public static string[] BackdropLines => Ch0Corpus.Lines;
    }
}
