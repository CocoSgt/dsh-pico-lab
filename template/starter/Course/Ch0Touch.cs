using System.Collections;
using UnityEngine;

namespace PicoWorld
{
    /// <summary>
    /// Starter chapter: one tile within reach. The narration asks you to touch it; touching it lights its rule
    /// and the lesson moves on. Replace the words and the meaning, keep the shape: say → wait for the hand → say.
    /// </summary>
    public class Ch0Touch : Chapter
    {
        public override string Title => "触碰";

        Tile _tile;
        bool _touched;

        public override IEnumerator Play()
        {
            var title = Art.Label(Course.Title, Root, new Vector3(0, 0.12f, L.read), Art.ReadTitle);
            title.alpha = 0;
            yield return Lesson.FadeText(title, 0, 1, 0.8f);

            yield return L.Say("c0_a", "这是一堂能走进去的课。每一步，都要由你的手来完成。");

            _tile = Art.Tile(Root, "碰", new Vector3(0, -0.07f, L.reach), 0.08f, 0.08f, 0.035f);
            yield return Art.Arrive(_tile.transform, 0.5f);
            var touch = _tile.gameObject.AddComponent<Touchable>();
            touch.halfExtents = new Vector3(0.05f, 0.05f, 0.04f);
            touch.onTouch = (_, at) =>
            {
                if (_touched) return;
                _touched = true;
                L.Sfx("snap");
                Burst.Spawn(at, Art.Amber, 30);
                _tile.Rule(Art.Amber, 0.9f);
            };

            // nothing is said at first: the tile answers an approaching hand, then a ghost hand shows the poke, then the voice
            yield return L.WaitFor(() => _touched, "c0_hint", "伸出手指，碰一下面前的方块。", cue: Cue.Poke(() => _tile.transform.position));
            yield return L.Say("c0_b", "手指碰到的地方会亮起来。接下来的每一节，都从这样一个动作开始。");
            yield return new WaitForSeconds(1f);
        }
    }
}
