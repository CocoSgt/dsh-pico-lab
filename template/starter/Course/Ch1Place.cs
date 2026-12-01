using System.Collections;
using UnityEngine;

namespace PicoWorld
{
    /// <summary>
    /// Starter chapter: pick up a tile and put it on the lit seat. Shows Grabbable (pinch / trigger), a drop zone,
    /// and returning home when the drop misses.
    /// </summary>
    public class Ch1Place : Chapter
    {
        public override string Title => "安放";

        bool _placed;

        public override IEnumerator Play()
        {
            var seatPos = new Vector3(0.12f, -0.09f, L.reach);
            var seat = Art.Plate(Root, seatPos + new Vector3(0, 0, 0.02f), 0.1f, 0.1f, 0.012f,
                Art.A(Art.Slate, 0.6f), Art.A(Art.Amber, 0.8f));
            var tile = Art.Tile(Root, "放", new Vector3(-0.12f, -0.07f, L.reach), 0.07f, 0.07f, 0.032f);
            yield return Art.Arrive(tile.transform, 0.5f);

            yield return L.Say("c1_a", "有些概念，要靠搬动来理解：把东西放到它该在的位置。");

            var grab = tile.gameObject.AddComponent<Grabbable>();
            grab.onGrab = _ => L.Sfx("pop", 1.05f, 0.6f);
            grab.onRelease = g =>
            {
                var local = Root.InverseTransformPoint(g.transform.position);
                if (Vector3.Distance(local, seatPos) < 0.08f)
                {
                    _placed = true;
                    g.enabled = false;
                    StartCoroutine(g.Fly(Root.TransformPoint(seatPos), 0.25f));
                    L.Sfx("done");
                    seat.Border(Art.Lit(Art.Amber), 0.003f);
                }
                else
                {
                    L.Sfx("error", 1f, 0.5f);
                    StartCoroutine(g.Fly(g.Home, 0.35f));
                }
            };

            yield return L.WaitFor(() => _placed, "c1_hint", "捏住方块，把它放到亮着的底座上。",
                cue: Cue.Drag(() => tile.transform.position, () => Root.TransformPoint(seatPos)));
            yield return L.Say("c1_b", "放对了。这就是这套课的全部手法：碰、捏、搬、推、拧，动作本身就是概念。");
            yield return new WaitForSeconds(1f);
        }
    }
}
