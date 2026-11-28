using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using MinecartNetwork.Models;
using MinecartNetwork.Services;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace MinecartNetwork.Menus;

public sealed class NetworkManagementMenu : IClickableMenu
{
    private const int PreferredWidth = 660;
    private const int PreferredHeight = 590;
    private const int ViewportMargin = 48;
    private const int MaxVisibleAttentionRows = 4;
    private const int AttentionRowHeight = 52;
    private const int AttentionRowGap = 6;

    private static readonly Rectangle MenuBoxSource = new(0, 256, 60, 60);
    private static readonly Color TextColor = new(86, 22, 12);
    private static readonly Color SubtleTextColor = new(120, 78, 48);
    private static readonly Color ButtonFill = new(255, 235, 177);
    private static readonly Color ButtonHoverFill = new(255, 216, 126);
    private static readonly Color RecoveryFill = new(255, 224, 168);
    private static readonly Color RecoveryHoverFill = new(255, 204, 120);

    private readonly IModHelper helper;
    private readonly StationManager stations;
    private readonly PlacementManager placement;
    private readonly ModConfig config;

    private bool controllerNavigationActive;
    private int selectedIndex;
    private int attentionScroll;

    public NetworkManagementMenu(
        IModHelper helper,
        StationManager stations,
        PlacementManager placement,
        ModConfig config)
        : base(
            (Game1.uiViewport.Width - GetMenuWidth()) / 2,
            (Game1.uiViewport.Height - GetMenuHeight()) / 2,
            GetMenuWidth(),
            GetMenuHeight(),
            showUpperRightCloseButton: true)
    {
        this.helper = helper;
        this.stations = stations;
        this.placement = placement;
        this.config = config;
    }

    private bool UseBasicStyle => ModConfig.IsBasicMenuStyle(this.config.MenuStyle);

    private int BuildCost => Math.Max(0, this.config.StationBuildCost);

    private bool CanAfford => Game1.player.Money >= this.BuildCost;

    private int AttentionTop => this.yPositionOnScreen + 216;

    private Rectangle BuildButton => new(
        this.xPositionOnScreen + 54,
        this.yPositionOnScreen + this.height - 88,
        Math.Max(1, this.width - 108),
        56
    );

    public override void receiveLeftClick(int x, int y, bool playSound = true)
    {
        this.controllerNavigationActive = false;

        if (this.upperRightCloseButton?.containsPoint(x, y) == true)
        {
            base.receiveLeftClick(x, y, playSound);
            return;
        }

        IReadOnlyList<MinecartStation> attention = this.GetAttentionStations();
        int visibleCount = Math.Min(MaxVisibleAttentionRows, Math.Max(0, attention.Count - this.attentionScroll));
        for (int visible = 0; visible < visibleCount; visible++)
        {
            int index = this.attentionScroll + visible;
            if (!this.GetAttentionRowBounds(visible).Contains(x, y))
                continue;

            this.selectedIndex = index;
            this.StartRecovery(attention[index]);
            return;
        }

        if (this.BuildButton.Contains(x, y))
        {
            this.selectedIndex = attention.Count;
            this.OpenBuildNamingMenu();
            return;
        }

        base.receiveLeftClick(x, y, playSound);
    }

    public override void receiveScrollWheelAction(int direction)
    {
        IReadOnlyList<MinecartStation> attention = this.GetAttentionStations();
        int maxScroll = Math.Max(0, attention.Count - MaxVisibleAttentionRows);
        if (maxScroll == 0)
        {
            base.receiveScrollWheelAction(direction);
            return;
        }

        this.controllerNavigationActive = false;
        int delta = direction > 0 ? -1 : 1;
        int next = Math.Clamp(this.attentionScroll + delta, 0, maxScroll);
        if (next != this.attentionScroll)
        {
            this.attentionScroll = next;
            Game1.playSound("shiny4");
        }
    }

    public override void receiveGamePadButton(Buttons button)
    {
        this.controllerNavigationActive = true;
        IReadOnlyList<MinecartStation> attention = this.GetAttentionStations();
        int selectableCount = attention.Count + 1;

        switch (button)
        {
            case Buttons.B:
                Game1.exitActiveMenu();
                return;

            case Buttons.DPadUp:
            case Buttons.LeftThumbstickUp:
                this.selectedIndex = Math.Clamp(this.selectedIndex - 1, 0, selectableCount - 1);
                this.EnsureSelectedVisible(attention.Count);
                Game1.playSound("shiny4");
                return;

            case Buttons.DPadDown:
            case Buttons.LeftThumbstickDown:
                this.selectedIndex = Math.Clamp(this.selectedIndex + 1, 0, selectableCount - 1);
                this.EnsureSelectedVisible(attention.Count);
                Game1.playSound("shiny4");
                return;

            case Buttons.A:
                if (this.selectedIndex < attention.Count)
                    this.StartRecovery(attention[this.selectedIndex]);
                else
                    this.OpenBuildNamingMenu();
                return;
        }

        base.receiveGamePadButton(button);
    }

    public override void draw(SpriteBatch b)
    {
        IReadOnlyList<MinecartStation> attention = this.GetAttentionStations();
        this.ClampAttentionScroll(attention.Count);
        this.selectedIndex = Math.Clamp(this.selectedIndex, 0, attention.Count);

        Rectangle viewport = new(0, 0, Game1.uiViewport.Width, Game1.uiViewport.Height);
        b.Draw(Game1.staminaRect, viewport, Color.Black * (this.UseBasicStyle ? 0.45f : 0.38f));

        Rectangle panel = new(this.xPositionOnScreen, this.yPositionOnScreen, this.width, this.height);
        if (this.UseBasicStyle)
        {
            this.Fill(b, panel, new Color(37, 31, 28) * 0.98f);
            this.Outline(b, panel, new Color(121, 88, 60), 5);
        }
        else
        {
            this.DrawVanillaBox(b, panel, Color.White, drawShadow: true);
        }

        string title = this.FitText(
            Game1.dialogueFont,
            this.helper.Translation.Get("management.title").ToString(),
            this.width - 108
        );
        this.DrawCenteredText(
            b,
            Game1.dialogueFont,
            title,
            new Rectangle(this.xPositionOnScreen + 40, this.yPositionOnScreen + 22, this.width - 80, 48),
            this.UseBasicStyle ? Color.Wheat : TextColor
        );

        this.DrawCenteredWrappedText(
            b,
            Game1.smallFont,
            this.helper.Translation.Get("management.description").ToString(),
            new Rectangle(this.xPositionOnScreen + 50, this.yPositionOnScreen + 78, this.width - 100, 58),
            this.UseBasicStyle ? Color.LightGray : SubtleTextColor,
            maxLines: 2,
            minScale: 0.62f
        );

        string balance = this.helper.Translation.Get("management.balance", new
        {
            money = FormatMoney(Game1.player.Money)
        }).ToString();
        this.DrawCenteredText(
            b,
            Game1.smallFont,
            balance,
            new Rectangle(this.xPositionOnScreen + 50, this.yPositionOnScreen + 136, this.width - 100, 34),
            this.UseBasicStyle ? Color.LightGray : SubtleTextColor
        );

        string attentionTitle = this.helper.Translation.Get("management.attention-title", new
        {
            count = attention.Count
        }).ToString();
        this.DrawCenteredText(
            b,
            Game1.smallFont,
            attentionTitle,
            new Rectangle(this.xPositionOnScreen + 50, this.yPositionOnScreen + 176, this.width - 100, 32),
            attention.Count > 0
                ? (this.UseBasicStyle ? Color.Wheat : new Color(150, 73, 35))
                : (this.UseBasicStyle ? Color.Gray : SubtleTextColor)
        );

        if (attention.Count == 0)
        {
            this.DrawCenteredWrappedText(
                b,
                Game1.smallFont,
                this.helper.Translation.Get("management.attention-none").ToString(),
                new Rectangle(this.xPositionOnScreen + 60, this.AttentionTop + 28, this.width - 120, 64),
                this.UseBasicStyle ? Color.Gray : SubtleTextColor,
                maxLines: 2,
                minScale: 0.72f
            );
        }
        else
        {
            int visibleCount = Math.Min(MaxVisibleAttentionRows, attention.Count - this.attentionScroll);
            for (int visible = 0; visible < visibleCount; visible++)
            {
                int index = this.attentionScroll + visible;
                bool selected = this.controllerNavigationActive && this.selectedIndex == index;
                this.DrawRecoveryRow(b, this.GetAttentionRowBounds(visible), attention[index], selected);
            }

            if (attention.Count > MaxVisibleAttentionRows)
            {
                string range = this.helper.Translation.Get("management.attention-range", new
                {
                    first = this.attentionScroll + 1,
                    last = Math.Min(attention.Count, this.attentionScroll + MaxVisibleAttentionRows),
                    count = attention.Count
                }).ToString();

                this.DrawCenteredText(
                    b,
                    Game1.smallFont,
                    range,
                    new Rectangle(this.xPositionOnScreen + 60, this.yPositionOnScreen + this.height - 130, this.width - 120, 28),
                    this.UseBasicStyle ? Color.Gray : SubtleTextColor
                );
            }
        }

        if (!this.CanAfford)
        {
            string insufficient = this.helper.Translation.Get("management.insufficient-funds", new
            {
                cost = FormatMoney(this.BuildCost)
            }).ToString();

            this.DrawCenteredText(
                b,
                Game1.smallFont,
                this.FitText(Game1.smallFont, insufficient, this.width - 120),
                new Rectangle(this.xPositionOnScreen + 50, this.yPositionOnScreen + this.height - 122, this.width - 100, 28),
                this.UseBasicStyle ? Color.Salmon : new Color(158, 56, 40)
            );
        }

        bool buildSelected = this.controllerNavigationActive && this.selectedIndex == attention.Count;
        this.DrawBuildButton(b, buildSelected);
        this.upperRightCloseButton?.draw(b);
        this.drawMouse(b);
    }

    private IReadOnlyList<MinecartStation> GetAttentionStations()
    {
        return this.stations.Stations
            .Where(station => station.RequiresRelocation)
            .OrderBy(station => station.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(station => station.LocationName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private Rectangle GetAttentionRowBounds(int visibleIndex)
    {
        return new Rectangle(
            this.xPositionOnScreen + 52,
            this.AttentionTop + visibleIndex * (AttentionRowHeight + AttentionRowGap),
            Math.Max(1, this.width - 104),
            AttentionRowHeight
        );
    }

    private void StartRecovery(MinecartStation station)
    {
        Game1.playSound("smallSelect");
        Game1.exitActiveMenu();

        if (this.placement.BeginRecovery(station))
            return;

        Game1.playSound("cancel");
        Game1.showRedMessage(
            this.helper.Translation.Get("management.recovery-could-not-start").ToString()
        );
        this.Reopen();
    }

    private void OpenBuildNamingMenu()
    {
        if (!this.CanAfford)
        {
            Game1.playSound("cancel");
            Game1.showRedMessage(this.helper.Translation.Get("management.insufficient-funds", new
            {
                cost = FormatMoney(this.BuildCost)
            }).ToString());
            return;
        }

        int cost = this.BuildCost;
        Game1.playSound("smallSelect");
        Game1.activeClickableMenu = new StationNamingMenu(
            name =>
            {
                if (string.IsNullOrWhiteSpace(name))
                {
                    this.Reopen();
                    return;
                }

                Game1.exitActiveMenu();
                if (this.placement.Begin(name.Trim(), buildCost: cost))
                    return;

                Game1.playSound("cancel");
                if (Game1.activeClickableMenu is null)
                {
                    Game1.showRedMessage(
                        this.helper.Translation.Get("management.could-not-start").ToString()
                    );
                }
            },
            this.helper.Translation.Get("management.name-prompt").ToString(),
            this.helper.Translation.Get("station.default-name").ToString()
        );
    }

    private void Reopen()
    {
        Game1.activeClickableMenu = new NetworkManagementMenu(
            this.helper,
            this.stations,
            this.placement,
            this.config
        );
    }

    private void EnsureSelectedVisible(int attentionCount)
    {
        if (this.selectedIndex >= attentionCount)
            return;

        if (this.selectedIndex < this.attentionScroll)
            this.attentionScroll = this.selectedIndex;
        else if (this.selectedIndex >= this.attentionScroll + MaxVisibleAttentionRows)
            this.attentionScroll = this.selectedIndex - MaxVisibleAttentionRows + 1;

        this.ClampAttentionScroll(attentionCount);
    }

    private void ClampAttentionScroll(int attentionCount)
    {
        this.attentionScroll = Math.Clamp(
            this.attentionScroll,
            0,
            Math.Max(0, attentionCount - MaxVisibleAttentionRows)
        );
    }

    private void DrawRecoveryRow(SpriteBatch b, Rectangle bounds, MinecartStation station, bool selected)
    {
        bool hovered = bounds.Contains(Game1.getMouseX(), Game1.getMouseY());
        bool highlighted = hovered || selected;

        string key = station.PlacementStatus == MinecartStation.PlacementLocationMissing
            ? "management.attention-missing"
            : "management.attention-relocate";
        string text = this.helper.Translation.Get(key, new
        {
            name = station.Name,
            location = station.LocationName
        }).ToString();
        text = this.FitText(Game1.smallFont, text, bounds.Width - 28);

        if (this.UseBasicStyle)
        {
            this.Fill(
                b,
                bounds,
                highlighted ? new Color(104, 73, 48) : new Color(69, 53, 43)
            );
            this.Outline(
                b,
                bounds,
                highlighted ? new Color(190, 132, 72) : new Color(130, 92, 60),
                highlighted ? 3 : 2
            );
            this.DrawCenteredText(b, Game1.smallFont, text, bounds, Color.White);
            return;
        }

        this.DrawVanillaBox(
            b,
            bounds,
            highlighted ? RecoveryHoverFill : RecoveryFill,
            drawShadow: highlighted
        );
        this.DrawCenteredText(b, Game1.smallFont, text, bounds, TextColor);
    }

    private void DrawBuildButton(SpriteBatch b, bool selected)
    {
        Rectangle bounds = this.BuildButton;
        bool hovered = bounds.Contains(Game1.getMouseX(), Game1.getMouseY());
        bool highlighted = this.CanAfford && (hovered || selected);

        string text = this.helper.Translation.Get("management.build", new
        {
            cost = FormatMoney(this.BuildCost)
        }).ToString();
        text = this.FitText(Game1.smallFont, text, bounds.Width - 32);

        Color textColor;
        if (this.UseBasicStyle)
        {
            Color fill = !this.CanAfford
                ? new Color(48, 46, 44)
                : highlighted ? new Color(94, 72, 55) : new Color(59, 50, 45);
            Color border = !this.CanAfford
                ? new Color(76, 72, 68)
                : highlighted ? new Color(155, 116, 80) : new Color(115, 86, 63);
            this.Fill(b, bounds, fill);
            this.Outline(b, bounds, border, highlighted ? 3 : 2);
            textColor = this.CanAfford ? Color.White : Color.Gray;
        }
        else
        {
            Color tint = !this.CanAfford
                ? new Color(205, 200, 184)
                : highlighted ? ButtonHoverFill : ButtonFill;
            this.DrawVanillaBox(b, bounds, tint, drawShadow: highlighted);
            textColor = this.CanAfford ? TextColor : Color.Gray;
        }

        this.DrawCenteredText(b, Game1.smallFont, text, bounds, textColor);
    }

    private void DrawCenteredText(
        SpriteBatch b,
        SpriteFont font,
        string text,
        Rectangle bounds,
        Color color)
    {
        Vector2 size = font.MeasureString(text);
        Vector2 position = new(
            bounds.X + (bounds.Width - size.X) / 2f,
            bounds.Y + (bounds.Height - size.Y) / 2f
        );

        if (!this.UseBasicStyle)
        {
            b.DrawString(
                font,
                text,
                position + new Vector2(2f, 2f),
                Color.Black * 0.20f
            );
        }

        b.DrawString(font, text, position, color);
    }

    private void DrawCenteredWrappedText(
        SpriteBatch b,
        SpriteFont font,
        string text,
        Rectangle bounds,
        Color color,
        int maxLines,
        float minScale)
    {
        float scale = 1f;
        List<string> lines = this.WrapText(font, text, bounds.Width, scale);

        while (lines.Count > maxLines && scale > minScale)
        {
            scale = Math.Max(minScale, scale - 0.04f);
            lines = this.WrapText(font, text, bounds.Width, scale);
        }

        // If a translation is exceptionally long, keep shrinking enough to preserve
        // the line limit instead of letting text escape into adjacent UI regions.
        while (lines.Count > maxLines && scale > 0.45f)
        {
            scale = Math.Max(0.45f, scale - 0.03f);
            lines = this.WrapText(font, text, bounds.Width, scale);
        }

        float lineHeight = font.LineSpacing * scale;
        float totalHeight = lines.Count * lineHeight;
        float y = bounds.Y + Math.Max(0f, (bounds.Height - totalHeight) / 2f);

        foreach (string line in lines)
        {
            Vector2 size = font.MeasureString(line) * scale;
            Vector2 position = new(
                bounds.X + (bounds.Width - size.X) / 2f,
                y
            );

            if (!this.UseBasicStyle)
            {
                b.DrawString(
                    font,
                    line,
                    position + new Vector2(2f, 2f),
                    Color.Black * 0.20f,
                    0f,
                    Vector2.Zero,
                    scale,
                    SpriteEffects.None,
                    0f
                );
            }

            b.DrawString(
                font,
                line,
                position,
                color,
                0f,
                Vector2.Zero,
                scale,
                SpriteEffects.None,
                0f
            );
            y += lineHeight;
        }
    }

    private void DrawVanillaBox(SpriteBatch b, Rectangle bounds, Color tint, bool drawShadow)
    {
        IClickableMenu.drawTextureBox(
            b,
            Game1.menuTexture,
            MenuBoxSource,
            bounds.X,
            bounds.Y,
            bounds.Width,
            bounds.Height,
            tint,
            1f,
            drawShadow
        );
    }

    private void Fill(SpriteBatch b, Rectangle bounds, Color color)
    {
        b.Draw(Game1.staminaRect, bounds, color);
    }

    private void Outline(SpriteBatch b, Rectangle bounds, Color color, int thickness)
    {
        this.Fill(b, new Rectangle(bounds.X, bounds.Y, bounds.Width, thickness), color);
        this.Fill(b, new Rectangle(bounds.X, bounds.Bottom - thickness, bounds.Width, thickness), color);
        this.Fill(b, new Rectangle(bounds.X, bounds.Y, thickness, bounds.Height), color);
        this.Fill(b, new Rectangle(bounds.Right - thickness, bounds.Y, thickness, bounds.Height), color);
    }

    private string FitText(SpriteFont font, string text, float maxWidth)
    {
        if (maxWidth <= 0 || font.MeasureString(text).X <= maxWidth)
            return text;

        const string suffix = "...";
        string candidate = text;
        while (candidate.Length > 0 && font.MeasureString(candidate + suffix).X > maxWidth)
            candidate = candidate[..^1];

        return candidate.Length == 0 ? suffix : candidate.TrimEnd() + suffix;
    }

    private List<string> WrapText(SpriteFont font, string text, float maxWidth, float scale = 1f)
    {
        var lines = new List<string>();
        if (maxWidth <= 0 || string.IsNullOrWhiteSpace(text))
        {
            lines.Add(text);
            return lines;
        }

        string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            lines.Add(text);
            return lines;
        }

        string current = words[0];

        for (int i = 1; i < words.Length; i++)
        {
            string candidate = current + " " + words[i];
            if (font.MeasureString(candidate).X * scale <= maxWidth)
            {
                current = candidate;
                continue;
            }

            lines.Add(current);
            current = words[i];
        }

        lines.Add(current);
        return lines;
    }

    private static string FormatMoney(int value)
        => Math.Max(0, value).ToString("N0");

    private static int GetMenuWidth()
    {
        int available = Math.Max(1, Game1.uiViewport.Width - ViewportMargin * 2);
        return Math.Min(PreferredWidth, available);
    }

    private static int GetMenuHeight()
    {
        int available = Math.Max(1, Game1.uiViewport.Height - ViewportMargin * 2);
        return Math.Min(PreferredHeight, available);
    }
}
