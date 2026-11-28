using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Menus;

namespace MinecartNetwork.Menus;

/// <summary>
/// A wider naming dialog for station names/categories.
/// Stardew's vanilla NamingMenu uses a narrow textbox with width limiting enabled,
/// which can stop accepting characters even when no explicit character limit was reached.
/// </summary>
internal sealed class StationNamingMenu : NamingMenu
{
    private const int MaxTextLength = 40;
    private const int MinTextBoxWidth = 320;
    private const int PreferredTextBoxWidth = 520;
    private const int HorizontalMargin = 48;
    private const int GapAfterTextBox = 16;
    private const int GapBetweenButtons = 8;
    private const int ButtonSize = 64;

    public StationNamingMenu(
        NamingMenu.doneNamingBehavior doneNaming,
        string title,
        string? defaultName = null)
        : base(doneNaming, title, defaultName)
    {
        int availableForText = Game1.uiViewport.Width
            - HorizontalMargin * 2
            - GapAfterTextBox
            - GapBetweenButtons
            - ButtonSize * 2;

        int textWidth = Math.Clamp(
            Math.Min(PreferredTextBoxWidth, availableForText),
            Math.Min(MinTextBoxWidth, Math.Max(1, availableForText)),
            Math.Max(1, availableForText)
        );

        int totalWidth = textWidth
            + GapAfterTextBox
            + ButtonSize
            + GapBetweenButtons
            + ButtonSize;

        int startX = Math.Max(HorizontalMargin, (Game1.uiViewport.Width - totalWidth) / 2);

        this.textBox.X = startX;
        this.textBox.Width = textWidth;
        this.textBox.limitWidth = false;
        this.textBox.textLimit = MaxTextLength;

        this.textBoxCC.bounds = new Rectangle(
            this.textBox.X,
            this.textBox.Y,
            this.textBox.Width,
            48
        );

        this.doneNamingButton.bounds = new Rectangle(
            this.textBox.X + this.textBox.Width + GapAfterTextBox,
            Game1.uiViewport.Height / 2 - 8,
            ButtonSize,
            ButtonSize
        );

        this.randomButton.bounds = new Rectangle(
            this.doneNamingButton.bounds.Right + GapBetweenButtons,
            Game1.uiViewport.Height / 2 + 4,
            ButtonSize,
            ButtonSize
        );
    }
}
