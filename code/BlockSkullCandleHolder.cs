using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using Vintagestory.API.Util;
namespace SkullTorchHolder;

public class BlockSkullCandleHolder : BlockTorchHolder
{
    private const string CandleItemCode = "game:candle";

    private const string StateEmpty  = "empty";
    private const string StateFilled = "filled";

    private const string OrientNorth   = "north";
    private const string OrientFloorSW = "floor-sw";
    private const string OrientFloorNW = "floor-nw";
    private const string OrientFloorNE = "floor-ne";
    private const string OrientFloorSE = "floor-se";

    private string GetState(Block block)
    {
        return block.Variant["state"] ?? StateEmpty;
    }

    private string GetOrientation(Block block)
    {
        return block.Variant["orientation"] ?? OrientNorth;
    }

    private string GetEyeColor(Block block)
    {
        return block.Variant["eyecolor"] ?? "none";
    }

    private string GetEyeColor(ItemStack itemstack)
    {
        if (itemstack?.Block == null) return "none";
        string color = itemstack.Block.Variant["eyecolor"];
        return color ?? "none";
    }

    // Block code order: skullcandleholder-{state}-{eyecolor}-{orientation}
    private Block GetVariantBlock(IWorldAccessor world, string state, string eyecolor, string orientation)
    {
        AssetLocation code = new AssetLocation(Code.Domain, $"skullcandleholder-{state}-{eyecolor}-{orientation}");
        Block? variant = world.GetBlock(code);
        if (variant == null)
        {
            world.Logger.Warning($"[SkullTorchHolder] Could not find block variant: {code}");
        }
        return variant ?? this;
    }

    public override bool TryPlaceBlock(IWorldAccessor world, IPlayer byPlayer, ItemStack itemstack, BlockSelection blockSel, ref string failureCode)
    {
        if (blockSel.Face == BlockFacing.UP)
        {
            return TryPlaceOnFloor(world, byPlayer, itemstack, blockSel, ref failureCode);
        }
        return base.TryPlaceBlock(world, byPlayer, itemstack, blockSel, ref failureCode);
    }

    private bool TryPlaceOnFloor(IWorldAccessor world, IPlayer byPlayer, ItemStack itemstack, BlockSelection blockSel, ref string failureCode)
    {
        BlockPos placePos = blockSel.Position;

        Block existingBlock = world.BlockAccessor.GetBlock(placePos);
        if (!existingBlock.IsReplacableBy(this))
        {
            failureCode = "notreplaceable";
            return false;
        }

        BlockFacing playerFacing = BlockFacing.HorizontalFromAngle(byPlayer.Entity.Pos.Yaw);
        string orientation = GetFloorCornerOrientation(playerFacing, blockSel.HitPosition);
        string eyecolor = GetEyeColor(itemstack);
        Block placingBlock = GetVariantBlock(world, StateEmpty, eyecolor, orientation);

        if (placingBlock == null)
        {
            failureCode = "nosuchblock";
            return false;
        }

        world.BlockAccessor.SetBlock(placingBlock.BlockId, placePos);
        world.BlockAccessor.TriggerNeighbourBlockUpdate(placePos);

        return true;
    }

    public override WorldInteraction[] GetPlacedBlockInteractionHelp(IWorldAccessor world, BlockSelection selection, IPlayer forPlayer)
    {
        if (GetState(this) == StateEmpty)
        {
            return new WorldInteraction[]
            {
            new WorldInteraction
            {
                ActionLangCode = "skulltorchholder:blockhelp-skullcandleholder-addcandle",
                MouseButton = EnumMouseButton.Right,
                Itemstacks = new ItemStack[]
                {
                    new ItemStack(world.GetItem(new AssetLocation(CandleItemCode)), 1)
                }
            }
            };
        }
        return new WorldInteraction[]
        {
        new WorldInteraction
        {
            ActionLangCode = "skulltorchholder:blockhelp-skullcandleholder-removecandle",
            MouseButton = EnumMouseButton.Right,
            Itemstacks = null
        }
        };
    }

    private string GetFloorCornerOrientation(BlockFacing playerFacing, Vec3d hitPos)
    {
        bool southHalf;
        bool eastHalf;

        if (playerFacing == BlockFacing.NORTH)
        {
            southHalf = hitPos.Z > 0.5;
            eastHalf = hitPos.X > 0.5;
        }
        else if (playerFacing == BlockFacing.SOUTH)
        {
            southHalf = hitPos.Z < 0.5;
            eastHalf = hitPos.X < 0.5;
        }
        else if (playerFacing == BlockFacing.EAST)
        {
            southHalf = hitPos.X > 0.5;
            eastHalf = hitPos.Z < 0.5;
        }
        else
        {
            southHalf = hitPos.X < 0.5;
            eastHalf = hitPos.Z > 0.5;
        }

        if (southHalf && eastHalf) return OrientFloorSE;
        if (southHalf && !eastHalf) return OrientFloorSW;
        if (!southHalf && !eastHalf) return OrientFloorNW;
        return OrientFloorNE;
    }

    public override void OnNeighbourBlockChange(IWorldAccessor world, BlockPos pos, BlockPos neibpos)
    {
        string orientation = GetOrientation(this);
        if (orientation.StartsWith("floor-"))
        {
            return;
        }
        base.OnNeighbourBlockChange(world, pos, neibpos);
    }

    public override ItemStack OnPickBlock(IWorldAccessor world, BlockPos pos)
    {
        string eyecolor = GetEyeColor(this);
        Block pickBlock = GetVariantBlock(world, StateEmpty, eyecolor, OrientNorth);
        return new ItemStack(pickBlock);
    }

    public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel)
    {
        if (world.Side == EnumAppSide.Client) return true;

        string currentState = GetState(this);
        string currentOrientation = GetOrientation(this);
        string currentEyeColor = GetEyeColor(this);

        ItemSlot activeSlot = byPlayer.InventoryManager.ActiveHotbarSlot;
        bool holdingCandle = activeSlot?.Itemstack?.Item?.Code?.PathStartsWith("candle") == true
                             && activeSlot.Itemstack.Item.Code.Domain == "game";

        if (currentState == StateEmpty && holdingCandle)
        {
            Block filledBlock = GetVariantBlock(world, StateFilled, currentEyeColor, currentOrientation);
            if (filledBlock == null) return false;

            world.BlockAccessor.SetBlock(filledBlock.BlockId, blockSel.Position);
            world.BlockAccessor.TriggerNeighbourBlockUpdate(blockSel.Position);

            activeSlot!.TakeOut(1);
            activeSlot!.MarkDirty();

            return true;
        }

        if (currentState == StateFilled && !holdingCandle && (activeSlot?.Empty ?? true))
        {
            Block emptyBlock = GetVariantBlock(world, StateEmpty, currentEyeColor, currentOrientation);
            if (emptyBlock == null) return false;

            world.BlockAccessor.SetBlock(emptyBlock.BlockId, blockSel.Position);
            world.BlockAccessor.TriggerNeighbourBlockUpdate(blockSel.Position);

            ItemStack candleStack = new ItemStack(world.GetItem(new AssetLocation(CandleItemCode)));
            if (candleStack?.Item != null && !byPlayer.InventoryManager.TryGiveItemstack(candleStack))
            {
                world.SpawnItemEntity(candleStack, byPlayer.Entity.Pos.XYZ);
            }

            return true;
        }

        return false;
    }
}
