using UnityEngine;

namespace Suixingtan
{
    // The actor stays on the XY gameplay plane. Only its visual model uses height.
    public sealed class LakeCharacter : MonoBehaviour
    {
        readonly MeshRenderer[] feet = new MeshRenderer[2];
        MaterialPropertyBlock tint;
        SpriteRenderer sprite;
        Transform model;
        MeshRenderer body;
        GameObject imported;
        Renderer[] importedViews;
        Transform leftLeg, rightLeg;
        Quaternion leftRest, rightRest;
        float yaw;
        float gait;
        static Color Color(int r, int g, int b) => new Color32((byte)r, (byte)g, (byte)b, 255);
        internal void Build(SpriteRenderer source, string character)
        {
            tint = new MaterialPropertyBlock();
            sprite = source;
            model = new GameObject(character + " · 立体角色").transform;
            model.SetParent(transform, false);
            bool reimu = character == "reimu", cirno = character == "cirno", dark = character == "lily_black";
            if (reimu)
            {
                imported = LakeTexturedModel.Import(model, "reimu", new Vector3(0, 2.65f, 0), false, out importedViews);
                if (imported)
                {
                    foreach (var part in imported.GetComponentsInChildren<Transform>())
                    {
                        if (part.name == "LakeLeftThigh")
                            leftLeg = part;
                        if (part.name == "LakeRightThigh")
                            rightLeg = part;
                    }

                    if (leftLeg && rightLeg)
                    {
                        leftRest = leftLeg.localRotation;
                        rightRest = rightLeg.localRotation;
                    }

                    sprite.enabled = false;
                    return;
                }
            }

            var skin = Color(248, 202, 176);
            var white = Color(246, 244, 228);
            var hair = reimu ? Color(57, 38, 40) : cirno ? Color(111, 205, 237) : Color(223, 187, 100);
            var dress = reimu ? Color(204, 48, 58) : cirno ? Color(61, 119, 210) : dark ? Color(94, 69, 132) : character == "daiyousei" ? Color(80, 157, 142) : Color(224, 221, 205);
            var ribbon = reimu ? Color(225, 52, 63) : cirno ? Color(58, 95, 177) : Color(122, 175, 155);
            var shoe = reimu ? Color(106, 44, 52) : Color(65, 71, 113);
            var form = new LakeMesh.Shape();
            form.Frustum(0, 0, .23f, .72f, .39f, .27f, .48f, dress);
            form.Frustum(0, 0, .65f, .99f, .22f, .19f, .82f, dress);
            form.Frustum(0, -.014f, .94f, 1.43f, .30f, .254f, .88f, skin, 10, .14f, .11f);
            form.Frustum(0, .047f, 1.25f, 1.50f, .313f, .261f, .88f, hair, 10, .14f, .12f);
            for (int side = -1; side <= 1; side += 2)
            {
                form.Frustum(side * .259f, .02f, .84f, 1.39f, .10f, .157f, .76f, hair, 7);
                form.Frustum(side * .288f, -.018f, .50f, .88f, .12f, .11f, .62f, white, 7);
                form.Frustum(side * .302f, -.04f, .48f, .61f, .076f, .073f, .86f, skin, 7);
                form.Box(side * .105f, -.243f, 1.141f, 1.217f, .052f, .034f, Color(64, 52, 66));
                form.Frustum(side * .17f, .12f, 1.45f, 1.64f, .17f, .076f, .61f, ribbon, 4, .5f, .087f);
                if (cirno || !reimu)
                {
                    var crystals = cirno ? Color(154, 222, 249) : Color(207, 235, 219);
                    for (int i = 0; i < (cirno ? 3 : 2); i++)
                        form.Frustum(side * (.31f + .075f * i), .21f + i * .062f, .42f + i * .13f, .78f + i * .16f, .091f, .067f, .65f, crystals, 4, .5f, .18f);
                }

                var leg = new LakeMesh.Shape();
                leg.Frustum(0, 0, .075f, .35f, .092f, .096f, .82f, white, 6);
                leg.Frustum(0, -.035f, 0, .119f, .118f, .14f, .85f, shoe, 7);
                feet[(side + 1) / 2] = leg.AddTo(model, "行走腿部", 1000);
            }

            form.Box(0, -.192f, .69f, .92f, .16f, .07f, reimu ? white : ribbon);
            if (reimu)
                form.Box(.346f, -.10f, .53f, 1.19f, .038f, .038f, Color(136, 95, 63));
            body = form.AddTo(model, "身体、服装和发饰", 1000);
            sprite.enabled = false;
        }

        internal void Pose(Vector2 direction, float walk)
        {
            if (direction.sqrMagnitude > .01f)
                yaw = Mathf.Atan2(direction.x, -direction.y) * Mathf.Rad2Deg;
            gait = Mathf.Sin(walk * 25) * .13f;
        }

        void LateUpdate()
        {
            var game = GameRoot.I;
            if (!game || !game.World.UsesLakeModels || !model)
                return;
            var world = game.World;
            model.position = world.LakePoint(transform.position);
            model.rotation = Quaternion.Euler(0, 0, yaw);
            float bob = Mathf.Abs(gait) * .35f;
            if (imported)
            {
                imported.transform.localPosition = new Vector3(0, 0, -bob * .7f);
                if (leftLeg && rightLeg)
                {
                    leftLeg.localRotation = leftRest * Quaternion.Euler(gait * 180, 0, 0);
                    rightLeg.localRotation = rightRest * Quaternion.Euler(-gait * 180, 0, 0);
                }
                else
                    imported.transform.localRotation = Quaternion.Euler(-90 + gait * 12, 0, gait * 18);
                tint.SetColor("_Tint", sprite.color);
                foreach (var renderer in importedViews)
                {
                    renderer.sortingOrder = sprite.sortingOrder;
                    renderer.SetPropertyBlock(tint);
                }

                return;
            }

            body.transform.localPosition = new Vector3(0, 0, -bob);
            for (int i = 0; i < feet.Length; i++)
            {
                float side = i == 0 ? -1 : 1;
                feet[i].transform.localPosition = new Vector3(side * .15f, side * gait, -Mathf.Max(0, side * gait) * .58f);
            }

            tint.SetColor("_Tint", sprite.color);
            body.sortingOrder = sprite.sortingOrder;
            body.SetPropertyBlock(tint);
            foreach (var foot in feet)
            {
                foot.sortingOrder = sprite.sortingOrder;
                foot.SetPropertyBlock(tint);
            }
        }

        internal void RestoreSprite()
        {
            sprite.enabled = true;
            model.gameObject.SetActive(false);
            Destroy(model.gameObject);
            enabled = false;
            Destroy(this);
        }
    }
}
