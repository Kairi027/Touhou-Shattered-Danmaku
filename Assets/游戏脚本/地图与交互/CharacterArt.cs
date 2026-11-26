// 按角色标识加载和切换立绘或地图角色的显示资源。
using System.Collections.Generic;
using UnityEngine;

namespace Suixingtan
{
    // Rev sheets: three columns, rows down/left/right/up, 32 pixels per frame.
    public sealed class CharacterArt : MonoBehaviour
    {
        static readonly Dictionary<string, Sprite[]> sheets = new Dictionary<string, Sprite[]>();
        SpriteRenderer view;
        LakeCharacter lakeModel;
        Sprite[] frames;
        int facing;
        float walkTime;
        public string Character { get; private set; }

        public int Facing => facing;
        public static string Boss(int stage, int id) => stage == 0 ? "cirno" : stage == 1 ? "meiling" : id == 2 ? "sakuya" : "remilia";
        public void Configure(string character)
        {
            Character = character;
            view = GetComponent<SpriteRenderer>();
            if (!sheets.TryGetValue(character, out frames) || frames == null || !frames[0])
            {
                var tex = Resources.Load<Texture2D>("角色素材/修订版/" + character);
                if (!tex || tex.width != 96 || tex.height != 128)
                {
                    Debug.LogError("角色行走图缺失或尺寸错误：" + character);
                    return;
                }

                // 角色图集有四行，每行是一个朝向的三张图。先切好 12 帧，后续同角色可以共用。
                frames = new Sprite[12];
                for (int row = 0; row < 4; row++)
                    for (int col = 0; col < 3; col++)
                    {
                        frames[row * 3 + col] = Sprite.Create(tex, new Rect(col * 32, (3 - row) * 32, 32, 32), new Vector2(.5f, .2f), 22.222222f);
                        frames[row * 3 + col].name = character + "_" + row + "_" + col;
                    }

                sheets[character] = frames;
            }

            transform.localScale = Vector3.one;
            view.color = Color.white;
            Pose(Vector2.zero, false);
            if (GameRoot.I && GameRoot.I.World && GameRoot.I.World.UsesLakeModels)
                UseLakeModel(true);
        }

        internal void UseLakeModel(bool useModel)
        {
            if (useModel && !lakeModel)
            {
                lakeModel = gameObject.AddComponent<LakeCharacter>();
                lakeModel.Build(view, Character);
                lakeModel.Pose(Vector2.zero, walkTime);
            }
            else if (!useModel && lakeModel)
            {
                lakeModel.RestoreSprite();
                lakeModel = null;
            }
        }

        // 行走图每一行对应一个朝向。站立时显示中间帧，行走时按 0、1、2、1 的顺序循环。
        public void Pose(Vector2 direction, bool walking)
        {
            if (frames == null || view == null)
                return;
            if (direction.sqrMagnitude > .01f)
                facing = Mathf.Abs(direction.x) > Mathf.Abs(direction.y) ? (direction.x < 0 ? 1 : 2) : (direction.y > 0 ? 3 : 0);
            if (walking)
                walkTime += Time.deltaTime;
            else
                walkTime = 0;
            if (lakeModel)
                lakeModel.Pose(direction, walkTime);
            // 走路按 0、1、2、1 循环，站立时取中间帧。有意义的移动或瞄准方向才会改变朝向。
            int phase = Mathf.FloorToInt(walkTime * 8) % 4;
            int column = walking ? (phase == 3 ? 1 : phase) : 1;
            view.sprite = frames[facing * 3 + column];
        }
    }
}
