using Cinemachine;
using UnityEngine;

namespace Suixingtan
{
    [DefaultExecutionOrder(150)]
    internal sealed class LakeOrbitCamera : MonoBehaviour
    {
        Camera view;
        CinemachineBrain brain;
        GameRoot game;
        bool orbiting;
        float yaw, zoom = 20;
        Vector3 target;
        void Awake()
        {
            view = GetComponent<Camera>();
            brain = GetComponent<CinemachineBrain>();
            game = GameRoot.I;
        }

        void LateUpdate()
        {
            if (!game.World.UsesLakeModels || !game.Player.gameObject.activeInHierarchy || (game.Mode != Flow.Explore && game.Mode != Flow.Battle && game.Mode != Flow.Result))
            {
                if (orbiting)
                {
                    orbiting = false;
                    view.orthographic = true;
                    view.transform.rotation = Quaternion.identity;
                    view.transform.position = new Vector3(game.Player.transform.position.x, game.Player.transform.position.y, -10);
                    brain.enabled = true;
                }

                return;
            }

            bool pressed = Input.GetMouseButton(2);
            if (!orbiting)
            {
                orbiting = true;
                brain.enabled = false;
                target = game.World.LakePoint(game.Player.transform.position, .55f);
                yaw = 0;
                zoom = 20;
            }

            if (pressed)
                yaw += Input.GetAxisRaw("Mouse X") * 5;
            if (Input.GetKeyDown(KeyCode.LeftBracket))
                yaw -= 45;
            if (Input.GetKeyDown(KeyCode.RightBracket))
                yaw += 45;
            if (Input.GetKeyDown(KeyCode.Home))
            {
                yaw = 0;
                zoom = 20;
            }

            if (!game.ItemOpen && !game.MapOpen)
                zoom = Mathf.Clamp(zoom - Input.mouseScrollDelta.y * 2.1f, 11, 62);
            var rotation = Quaternion.AngleAxis(yaw, Vector3.forward);
            var offset = rotation * new Vector3(0, -.63f, -.78f) * zoom;
            var player = game.World.LakePoint(game.Player.transform.position, .55f);
            const float snap = 20;
            target = Vector3.Distance(target, player) > snap ? player : Vector3.Lerp(target, player, 1 - Mathf.Exp(-12 * Time.unscaledDeltaTime));
            Vector3 focus = target;
            view.orthographic = false;
            view.fieldOfView = 50;
            view.transform.SetPositionAndRotation(focus + offset, Quaternion.LookRotation(-offset, Vector3.back));
        }

        internal static Vector2 MapMovement(Camera camera, Vector2 input)
        {
            Vector2 north = ((Vector2)camera.transform.forward).normalized;
            if (north.sqrMagnitude < .01f)
                return input;
            return (Vector2)camera.transform.right * input.x + north * input.y;
        }

        internal static Vector2 AimAt(Camera camera, ExploreWorld world, Vector3 mouse, Vector2 player)
        {
            Ray ray = camera.ScreenPointToRay(mouse);
            if (ray.direction.z <= .04f)
                return player + (Vector2)ray.direction * 30;
            float start = Mathf.Max(0, (-15f - ray.origin.z) / ray.direction.z);
            float end = (7f - ray.origin.z) / ray.direction.z;
            for (float t = start; t <= end; t += .45f)
            {
                var sample = ray.GetPoint(t);
                if (sample.z < world.LakePoint(sample, .45f).z)
                    continue;
                float low = Mathf.Max(start, t - .45f), high = t;
                for (int i = 0; i < 5; i++)
                {
                    float mid = (low + high) * .5f;
                    var p = ray.GetPoint(mid);
                    if (p.z < world.LakePoint(p, .45f).z)
                        low = mid;
                    else
                        high = mid;
                }

                return ray.GetPoint(high);
            }

            return ray.GetPoint(Mathf.Max(0, -ray.origin.z / ray.direction.z));
        }
    }
}
