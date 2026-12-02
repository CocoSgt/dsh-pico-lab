using System.Collections;
using UnityEngine;

namespace PicoWorld
{
    /// <summary>
    /// The opening: straight into the subject, no lesson on how to use anything. The title comes up in front,
    /// one line names what today is about, then the title floats to within reach and breathes. Nothing says what
    /// to do: it brightens and leans towards a hand that comes near, and touching it (or pushing through it)
    /// starts the lesson. Only after a long wait does a ghost hand show it, and later the voice invites.
    /// Replace the line and the picture with the first image of this subject; keep the shape.
    /// </summary>
    public class ChIntro : Chapter
    {
        public override string Title => Course.Title;
        public override bool Prelude => true;

        public override IEnumerator Play()
        {
            var len = Mathf.Max(2, Course.Title.Length);
            var title = Art.Tile(Root, Course.Title, new Vector3(0, 0.1f, L.read), 0.045f * len + 0.05f, 0.085f, 0.03f);
            yield return Art.Arrive(title.transform, 0.8f);
            yield return L.Say("i_topic", "今天，一起来看看__TITLE__。");

            // the title comes to the hand
            var from = title.transform.localPosition;
            var rest = new Vector3(0, -0.06f, L.reach);
            yield return Art.Tween(0.8f, t => title.transform.localPosition = Vector3.Lerp(from, rest, WorldKit.EaseInOut(t)));
            title.Rule(Art.Amber, 0.6f);
            Hover.On(title.gameObject);

            bool started = false;
            var touch = title.gameObject.AddComponent<Touchable>();
            touch.halfExtents = new Vector3(0.025f * len + 0.03f, 0.05f, 0.04f);
            touch.onTouch = (_, at) =>
            {
                if (started) return;
                started = true;
                L.Sfx("done");
                Burst.Spawn(at, Art.Amber, 30);
                title.Focus(Art.Amber, 1f);
            };
            yield return L.WaitFor(() => started, "i_hint", "准备好了，就伸手推开它，走进去。", cue: Cue.Push(() => title.transform.position, () => title.transform.position + L.Facing * Vector3.forward * 0.12f));
            yield return new WaitForSeconds(0.7f);
        }
    }
}
