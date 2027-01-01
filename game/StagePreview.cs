using Bts.Sim;
using Godot;

namespace Bts.Game;

/// <summary>A small picture of the chosen stage, in a frame.</summary>
internal sealed partial class StagePreview : Control
{
    private const float Frame = 3;

    private StageId? _stage;
    private StagePictures? _pictures;

    public StagePreview()
    {
        CustomMinimumSize = Size = new Vector2(96, 54);
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
    }

    public void Show(StageId stage)
    {
        if (stage == _stage)
            return;

        _stage = stage;
        _pictures = new StagePictures(stage);
        QueueRedraw();
    }

    public override void _Draw()
    {
        var all = new Rect2(Vector2.Zero, Size);
        DrawRect(all.Grow(Frame), Look.Soot);
        _pictures?.DrawSmall(this, all);
    }
}
