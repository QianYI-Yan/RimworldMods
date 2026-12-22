using MoonLightQoL.Storage;
using Verse;

namespace MoonLightQoL
{
    public class MoonLightQoLGameComponent : GameComponent
    {
        public MoonLightQoLGameComponent(Game game)
        {
        }

        public override void GameComponentUpdate()
        {
            // 储存目标缓存只在一个渲染帧内复用，帧首清理避免长期持有地图对象。
            StorageResetUtility.ClearCache();
        }
    }
}
