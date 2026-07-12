using Vintagestory.API.Common;

namespace SkullTorchHolder;

public class SkullTorchHolderMod : ModSystem
{
    public override void Start(ICoreAPI api)
    {
        base.Start(api);
        api.RegisterBlockClass("BlockSkullCandleHolder", typeof(BlockSkullCandleHolder));
    }
}
