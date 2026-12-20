using LiveSplit.Model;
using LiveSplit.TimeFormatters;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Windows.Forms;

namespace LiveSplit.UI.Components;

[GlobalFontConsumer(GlobalFont.TimesFont | GlobalFont.TextFont)]
public class SplitComponent : IComponent
{
    public ISegment Split { get; set; }

    protected SimpleLabel NameLabel { get; set; }
    public SplitsSettings Settings { get; set; }

    protected int FrameCount { get; set; }

    public GraphicsCache Cache { get; set; }
    protected bool NeedUpdateAll { get; set; }
    protected bool IsActive { get; set; }

    protected TimeAccuracy CurrentAccuracy { get; set; }
    protected TimeAccuracy CurrentDeltaAccuracy { get; set; }
    protected bool CurrentDropDecimals { get; set; }

    protected ITimeFormatter TimeFormatter { get; set; }
    protected ITimeFormatter DeltaTimeFormatter { get; set; }

    private float twoRowBaseHeight = 25f;
    private float AutosizedIconSize => Settings.SplitHeight + (Settings.Display2Rows ? twoRowBaseHeight : 25f);
    protected int IconWidth => DisplayIcon ? (int)((Settings.AutosizeIcons ? AutosizedIconSize : Settings.IconSize) + 7.5f) : 0;
    private float GetIconSize(float height) => Math.Min(Settings.AutosizeIcons ? AutosizedIconSize : Settings.IconSize, height);
    private int GetIconWidth(float height) => DisplayIcon ? (int)(GetIconSize(height) + 7.5f) : 0;

    public bool DisplayIcon { get; set; }
    public bool IsSplitBehindCurrentSplit { get; set; }
    public bool IsHighlight { get; set; }
    public bool IsSplitBehindHighlightSplit { get; set; }

    public Image ShadowImage { get; set; }
    protected Image OldImage { get; set; }

    public float PaddingTop => 0f;
    public float PaddingLeft => 0f;
    public float PaddingBottom => 0f;
    public float PaddingRight => 0f;

    public IEnumerable<ColumnData> ColumnsList { get; set; }
    public IList<SimpleLabel> LabelsList { get; set; }
    protected List<(int exLength, float exWidth, float width)> ColumnWidths { get; }

    public float VerticalHeight { get; set; }

    public float MinimumWidth
        => CalculateLabelsWidth() + IconWidth + 10;

    public float HorizontalWidth
        => Settings.SplitWidth + CalculateLabelsWidth() + IconWidth;

    public float MinimumHeight { get; set; }

    public IDictionary<string, Action> ContextMenuControls => null;

    public SplitComponent(SplitsSettings settings, IEnumerable<ColumnData> columnsList, List<(int exLength, float exWidth, float width)> columnWidths)
    {
        NameLabel = new SimpleLabel()
        {
            HorizontalAlignment = StringAlignment.Near,
            X = 8,
        };
        Settings = settings;
        ColumnsList = columnsList;
        ColumnWidths = columnWidths;
        TimeFormatter = new SplitTimeFormatter(Settings.SplitTimesAccuracy);
        DeltaTimeFormatter = new DeltaSplitTimeFormatter(Settings.DeltasAccuracy, Settings.DropDecimals)
        {
            UseCustomDeltaTimeFormatter = true
        };
        MinimumHeight = 25;
        VerticalHeight = 31;

        NeedUpdateAll = true;
        IsActive = false;

        Cache = new GraphicsCache();
        LabelsList = [];
    }

    private void DrawGeneral(Graphics g, LiveSplitState state, float width, float height, LayoutMode mode)
    {
        if (NeedUpdateAll)
        {
            UpdateAll(state);
        }

        if (Settings.BackgroundGradient == ExtendedGradientType.Alternating)
        {
            g.FillRectangle(new SolidBrush(
                (state.Run.IndexOf(Split) % 2) + (Settings.ShowColumnLabels ? 1 : 0) == 1
                ? Settings.BackgroundColor2
                : Settings.BackgroundColor
                ), 0, 0, width, height);
        }

        NameLabel.ShadowColor = state.LayoutSettings.ShadowsColor;
        NameLabel.OutlineColor = state.LayoutSettings.TextOutlineColor;
        foreach (SimpleLabel label in LabelsList)
        {
            label.ShadowColor = state.LayoutSettings.ShadowsColor;
            label.OutlineColor = state.LayoutSettings.TextOutlineColor;
        }

        if (Settings.SplitTimesAccuracy != CurrentAccuracy)
        {
            TimeFormatter = new SplitTimeFormatter(Settings.SplitTimesAccuracy);
            CurrentAccuracy = Settings.SplitTimesAccuracy;
        }

        if (Settings.DeltasAccuracy != CurrentDeltaAccuracy || Settings.DropDecimals != CurrentDropDecimals)
        {
            DeltaTimeFormatter = new DeltaSplitTimeFormatter(Settings.DeltasAccuracy, Settings.DropDecimals)
            {
                UseCustomDeltaTimeFormatter = true
            };
            CurrentDeltaAccuracy = Settings.DeltasAccuracy;
            CurrentDropDecimals = Settings.DropDecimals;
        }

        if (Split != null)
        {

            if (mode == LayoutMode.Vertical)
            {
                NameLabel.VerticalAlignment = StringAlignment.Center;
                NameLabel.Y = 0;
                NameLabel.Height = height;
                foreach (SimpleLabel label in LabelsList)
                {
                    label.VerticalAlignment = StringAlignment.Center;
                    label.Y = 0;
                    label.Height = height;
                }
            }
            else
            {
                NameLabel.VerticalAlignment = StringAlignment.Near;
                NameLabel.Y = 0;
                NameLabel.Height = 50;
                foreach (SimpleLabel label in LabelsList)
                {
                    label.VerticalAlignment = StringAlignment.Far;
                    label.Y = height - 50;
                    label.Height = 50;
                }
            }

            if (IsActive)
            {
                var currentSplitBrush = new LinearGradientBrush(
                    new PointF(0, 0),
                    Settings.CurrentSplitGradient == GradientType.Horizontal
                    ? new PointF(width, 0)
                    : new PointF(0, height),
                    Settings.CurrentSplitTopColor,
                    Settings.CurrentSplitGradient == GradientType.Plain
                    ? Settings.CurrentSplitTopColor
                    : Settings.CurrentSplitBottomColor);
                g.FillRectangle(currentSplitBrush, 0, 0, width, height);
            }

            if (IsHighlight)
            {
                var color = Color.FromArgb(106, 255, 255, 255);
                using var highlightPen = new Pen(color);
                g.DrawRectangle(highlightPen, 0.5f, 0.5f, width - 1, height - 1);
            }

            bool isSplitBehindCurrentSplit = IsSplitBehindCurrentSplit && Settings.IsBehindCurrentSplit;
            bool isSplitBehindHighlightSplit = IsSplitBehindHighlightSplit && Settings.IsBehindHighlightSplit;
            bool isSplitBehind = isSplitBehindCurrentSplit || isSplitBehindHighlightSplit;

            Image icon = isSplitBehind ? LiveSplitStateHelper.ConvertImageToGrayscale(Split.Icon) : Split.Icon;
            if (DisplayIcon && icon != null)
            {
                Image shadow = ShadowImage;

                if (OldImage != icon)
                {
                    ImageAnimator.Animate(icon, (s, o) => { });
                    ImageAnimator.Animate(shadow, (s, o) => { });
                    OldImage = icon;
                }

                float iconSize = GetIconSize(height);
                float drawWidth = iconSize;
                float drawHeight = iconSize;
                float shadowWidth = iconSize * (5 / 4f);
                float shadowHeight = iconSize * (5 / 4f);
                if (icon.Width > icon.Height)
                {
                    float ratio = icon.Height / (float)icon.Width;
                    drawHeight *= ratio;
                    shadowHeight *= ratio;
                }
                else
                {
                    float ratio = icon.Width / (float)icon.Height;
                    drawWidth *= ratio;
                    shadowWidth *= ratio;
                }

                ImageAnimator.UpdateFrames(shadow);
                if (Settings.IconShadows && shadow != null)
                {
                    g.DrawImage(
                        shadow,
                        7 + ((iconSize * (5 / 4f) - shadowWidth) / 2) - 0.7f,
                        ((height - iconSize) / 2.0f) + ((iconSize * (5 / 4f) - shadowHeight) / 2) - 0.7f,
                        shadowWidth,
                        shadowHeight);
                }

                ImageAnimator.UpdateFrames(icon);

                g.DrawImage(
                    icon,
                    7 + ((iconSize - drawWidth) / 2),
                    ((height - iconSize) / 2.0f) + ((iconSize - drawHeight) / 2),
                    drawWidth,
                    drawHeight);
            }

            int iconWidth = GetIconWidth(height);

            NameLabel.Font = state.LayoutSettings.TextFont;
            NameLabel.X = 5 + iconWidth;
            NameLabel.HasShadow = state.LayoutSettings.DropShadows;

            if (ColumnsList.Count() == LabelsList.Count)
            {
                while (ColumnWidths.Count < LabelsList.Count)
                {
                    ColumnWidths.Add((0, 0f, 0f));
                }

                float curX = width - 7;
                float nameX = width - 7;
                foreach (SimpleLabel label in LabelsList.Reverse())
                {
                    int i = LabelsList.IndexOf(label);
                    float labelWidth = ColumnWidths[i].width;

                    label.Width = labelWidth + 20;
                    curX -= labelWidth + 5;
                    label.X = curX - 15;

                    label.Font = state.LayoutSettings.TimesFont;
                    label.HasShadow = state.LayoutSettings.DropShadows;
                    label.IsMonospaced = true;
                    label.Draw(g);

                    if (!string.IsNullOrEmpty(label.Text))
                    {
                        nameX = curX + labelWidth + 5 - label.ActualWidth;
                        if (ColumnWidths[i].exWidth < label.ActualWidth)
                        {
                            ColumnWidths[i] = (label.Text.Length, label.ActualWidth, labelWidth);
                        }
                    }
                }

                NameLabel.Width = (mode == LayoutMode.Horizontal ? width - 10 : nameX) - iconWidth;
                NameLabel.Draw(g);
            }
        }
        else
        {
            DisplayIcon = Settings.DisplayIcons;
        }
    }

    public void DrawVertical(Graphics g, LiveSplitState state, float width, Region clipRegion)
    {
        if (Settings.Display2Rows)
        {
            twoRowBaseHeight = 0.85f * (g.MeasureString("A", state.LayoutSettings.TimesFont).Height + g.MeasureString("A", state.LayoutSettings.TextFont).Height);
            VerticalHeight = Settings.SplitHeight + twoRowBaseHeight;
            DrawGeneral(g, state, width, VerticalHeight, LayoutMode.Horizontal);
        }
        else
        {
            VerticalHeight = Settings.SplitHeight + 25;
            DrawGeneral(g, state, width, VerticalHeight, LayoutMode.Vertical);
        }
    }

    public void DrawHorizontal(Graphics g, LiveSplitState state, float height, Region clipRegion)
    {
        MinimumHeight = 0.85f * (g.MeasureString("A", state.LayoutSettings.TimesFont).Height + g.MeasureString("A", state.LayoutSettings.TextFont).Height);
        twoRowBaseHeight = MinimumHeight;
        DrawGeneral(g, state, HorizontalWidth, height, LayoutMode.Horizontal);
    }

    public string ComponentName => "Split";

    public Control GetSettingsControl(LayoutMode mode)
    {
        throw new NotSupportedException();
    }

    public void SetSettings(System.Xml.XmlNode settings)
    {
        throw new NotSupportedException();
    }

    public System.Xml.XmlNode GetSettings(System.Xml.XmlDocument document)
    {
        throw new NotSupportedException();
    }

    public string UpdateName => throw new NotSupportedException();

    public string XMLURL => throw new NotSupportedException();

    public string UpdateURL => throw new NotSupportedException();

    public Version Version => throw new NotSupportedException();

    protected void UpdateAll(LiveSplitState state)
    {
        if (Split != null)
        {
            RecreateLabels();

            if (Settings.AutomaticAbbreviations)
            {
                if (NameLabel.Text != Split.Name || NameLabel.AlternateText is not { Count: > 0 })
                {
                    NameLabel.AlternateText = [.. Split.Name.GetAbbreviations()];
                }
            }
            else if (NameLabel.AlternateText is { Count: > 0 })
            {
                NameLabel.AlternateText.Clear();
            }

            NameLabel.Text = Split.Name;

            int splitIndex = state.Run.IndexOf(Split);
            IsSplitBehindCurrentSplit = splitIndex < state.CurrentSplitIndex;
            IsHighlight = SplitsSettings.HilightSplit == Split;
            IsSplitBehindHighlightSplit = SplitsSettings.HilightSplit == null ? IsSplitBehindCurrentSplit : splitIndex < state.Run.IndexOf(SplitsSettings.HilightSplit);
            NameLabel.ForeColor =
                !Settings.OverrideTextColor ? state.LayoutSettings.TextColor
                : splitIndex < state.CurrentSplitIndex || (IsSplitBehindHighlightSplit && splitIndex != state.CurrentSplitIndex) ? Settings.BeforeNamesColor
                : Split == state.CurrentSplit ? Settings.CurrentNamesColor
                : Settings.AfterNamesColor;

            foreach (SimpleLabel label in LabelsList)
            {
                ColumnData column = ColumnsList.ElementAt(LabelsList.IndexOf(label));
                UpdateColumn(state, label, column);
            }
        }
    }

    protected void UpdateColumn(LiveSplitState state, SimpleLabel label, ColumnData data)
    {
        label.TextSegments = null;

        string comparison = data.Comparison == "Current Comparison" ? state.CurrentComparison : data.Comparison;
        if (!state.Run.Comparisons.Contains(comparison))
        {
            comparison = state.CurrentComparison;
        }

        TimingMethod timingMethod = state.CurrentTimingMethod;
        if (data.TimingMethod == "Real Time")
        {
            timingMethod = TimingMethod.RealTime;
        }
        else if (data.TimingMethod == "Game Time")
        {
            timingMethod = TimingMethod.GameTime;
        }

        ColumnType type = data.Type;

        int splitIndex = state.Run.IndexOf(Split);
        if (splitIndex < state.CurrentSplitIndex)
        {
            if (type is ColumnType.SplitTime or ColumnType.SegmentTime or ColumnType.CustomVariable)
            {
                label.ForeColor = Settings.OverrideTimesColor ? Settings.BeforeTimesColor : state.LayoutSettings.TextColor;

                if (type == ColumnType.SplitTime)
                {
                    label.Text = TimeFormatter.Format(Split.SplitTime[timingMethod]);
                }
                else if (type == ColumnType.SegmentTime)
                {
                    TimeSpan? segmentTime = LiveSplitStateHelper.GetPreviousSegmentTime(state, splitIndex, timingMethod);
                    label.Text = TimeFormatter.Format(segmentTime);
                }
                else if (type == ColumnType.CustomVariable)
                {
                    Split.CustomVariableValues.TryGetValue(data.Name, out string text);
                    label.Text = text ?? "";
                }
            }

            if (type is ColumnType.DeltaorSplitTime or ColumnType.DeltaandSplitTime or ColumnType.Delta)
            {
                TimeSpan? deltaTime = Split.SplitTime[timingMethod] - Split.Comparisons[comparison][timingMethod];
                Color? color = LiveSplitStateHelper.GetSplitColor(state, deltaTime, splitIndex, true, true, comparison, timingMethod)
                    ?? (Settings.OverrideTimesColor ? Settings.BeforeTimesColor : state.LayoutSettings.TextColor);
                label.ForeColor = color.Value;

                if (type == ColumnType.DeltaorSplitTime)
                {
                    label.Text = deltaTime != null ? DeltaTimeFormatter.Format(deltaTime) : TimeFormatter.Format(Split.SplitTime[timingMethod]);
                }
                else if (type == ColumnType.DeltaandSplitTime)
                {
                    Color splitTimeColor = Settings.OverrideTimesColor ? Settings.BeforeTimesColor : state.LayoutSettings.TextColor;
                    label.Text = FormatDeltaAndSplitTime(label, deltaTime, Split.SplitTime[timingMethod], color.Value, splitTimeColor);
                }

                else if (type == ColumnType.Delta)
                {
                    label.Text = DeltaTimeFormatter.Format(deltaTime);
                }
            }

            else if (type is ColumnType.SegmentDeltaorSegmentTime or ColumnType.SegmentDeltaandSegmentTime or ColumnType.SegmentDelta)
            {
                TimeSpan? segmentDelta = LiveSplitStateHelper.GetPreviousSegmentDelta(state, splitIndex, comparison, timingMethod);
                Color? color = LiveSplitStateHelper.GetSplitColor(state, segmentDelta, splitIndex, false, true, comparison, timingMethod)
                    ?? (Settings.OverrideTimesColor ? Settings.BeforeTimesColor : state.LayoutSettings.TextColor);
                label.ForeColor = color.Value;

                if (type == ColumnType.SegmentDeltaorSegmentTime)
                {
                    label.Text = segmentDelta != null
                        ? DeltaTimeFormatter.Format(segmentDelta)
                        : TimeFormatter.Format(LiveSplitStateHelper.GetPreviousSegmentTime(state, splitIndex, timingMethod));
                }
                else if (type == ColumnType.SegmentDelta)
                {
                    label.Text = DeltaTimeFormatter.Format(segmentDelta);
                }
                else if (type == ColumnType.SegmentDeltaandSegmentTime)
                {
                    Color splitTimeColor = Settings.OverrideTimesColor ? Settings.BeforeTimesColor : state.LayoutSettings.TextColor;
                    label.Text = FormatDeltaAndSplitTime(label, segmentDelta, LiveSplitStateHelper.GetPreviousSegmentTime(state, splitIndex, timingMethod), color.Value, splitTimeColor);
                }
            }
        }
        else
        {
            Color splitTimeColor = Split == state.CurrentSplit
                ? Settings.OverrideTimesColor ? Settings.CurrentTimesColor : state.LayoutSettings.TextColor
                : IsSplitBehindHighlightSplit
                ? Settings.OverrideTimesColor ? Settings.BeforeTimesColor : state.LayoutSettings.TextColor
                : Settings.OverrideTimesColor ? Settings.AfterTimesColor : state.LayoutSettings.TextColor;

            TimeSpan? comparisonSegmentTime = null;
            if (type is ColumnType.SplitTime or ColumnType.SegmentTime or ColumnType.DeltaorSplitTime or ColumnType.DeltaandSplitTime or ColumnType.SegmentDeltaorSegmentTime or ColumnType.SegmentDeltaandSegmentTime or ColumnType.CustomVariable)
            {
                label.ForeColor = splitTimeColor;

                if (type is ColumnType.SplitTime or ColumnType.DeltaorSplitTime or ColumnType.DeltaandSplitTime)
                {
                    label.Text = TimeFormatter.Format(Split.Comparisons[comparison][timingMethod]);
                }
                else if (type is ColumnType.SegmentTime or ColumnType.SegmentDeltaorSegmentTime or ColumnType.SegmentDeltaandSegmentTime)
                {
                    TimeSpan? comparisonSplitTime = Split.Comparisons[comparison][timingMethod];
                    TimeSpan previousTime = TimeSpan.Zero;
                    for (int index = splitIndex - 1; index >= 0; index--)
                    {
                        TimeSpan? comparisonTime = state.Run[index].Comparisons[comparison][timingMethod];
                        if (comparisonTime != null)
                        {
                            previousTime = comparisonTime.Value;
                            break;
                        }
                    }

                    comparisonSegmentTime = comparisonSplitTime - previousTime;
                    label.Text = TimeFormatter.Format(comparisonSegmentTime);
                }
                else if (type is ColumnType.CustomVariable)
                {
                    if (splitIndex == state.CurrentSplitIndex)
                    {
                        label.Text = state.Run.Metadata.CustomVariableValue(data.Name) ?? "";
                    }
                    else if (splitIndex > state.CurrentSplitIndex)
                    {
                        label.Text = "";
                    }
                }
            }

            //Live Delta
            bool splitDelta = type is ColumnType.DeltaorSplitTime or ColumnType.DeltaandSplitTime or ColumnType.Delta;
            TimeSpan? bestDelta = LiveSplitStateHelper.CheckLiveDelta(state, splitDelta, comparison, timingMethod);
            if (bestDelta != null
                && Split == state.CurrentSplit
                && type is ColumnType.DeltaorSplitTime or ColumnType.DeltaandSplitTime or ColumnType.Delta or ColumnType.SegmentDeltaorSegmentTime or ColumnType.SegmentDeltaandSegmentTime or ColumnType.SegmentDelta)
            {
                Color deltaColor = Settings.OverrideDeltasColor ? Settings.DeltasColor : state.LayoutSettings.TextColor;
                if (type == ColumnType.DeltaandSplitTime)
                {
                    label.Text = FormatDeltaAndSplitTime(label, bestDelta, Split.Comparisons[comparison][timingMethod], deltaColor, splitTimeColor);
                }
                else if (type == ColumnType.SegmentDeltaandSegmentTime)
                {
                    label.Text = FormatDeltaAndSplitTime(label, bestDelta, comparisonSegmentTime, deltaColor, splitTimeColor);
                }
                else
                {
                    label.Text = DeltaTimeFormatter.Format(bestDelta);
                }

                label.ForeColor = deltaColor;
            }
            else if (type is ColumnType.Delta or ColumnType.SegmentDelta)
            {
                label.Text = "";
            }
        }
    }

    private string FormatDeltaAndSplitTime(SimpleLabel label, TimeSpan? delta, TimeSpan? splitTime, Color deltaColor, Color splitTimeColor)
    {
        string formattedDelta = DeltaTimeFormatter.Format(delta);
        string formattedSplitTime = TimeFormatter.Format(splitTime);
        if (delta == null)
        {
            label.TextSegments = [new SimpleLabel.TextSegment(formattedSplitTime, splitTimeColor)];
            return formattedSplitTime;
        }

        if (splitTime == null)
        {
            label.TextSegments = [new SimpleLabel.TextSegment(formattedDelta, deltaColor)];
            return formattedDelta;
        }

        label.TextSegments =
        [
            new SimpleLabel.TextSegment(formattedDelta, deltaColor),
            new SimpleLabel.TextSegment($" / {formattedSplitTime}", splitTimeColor)
        ];
        return $"{formattedDelta} / {formattedSplitTime}";
    }

    protected float CalculateLabelsWidth()
    {
        if (ColumnWidths != null)
        {
            return ColumnWidths.Sum(e => e.width) + (5 * ColumnWidths.Count());
        }

        return 0f;
    }

    protected void RecreateLabels()
    {
        if (ColumnsList != null && LabelsList.Count != ColumnsList.Count())
        {
            LabelsList.Clear();
            foreach (ColumnData column in ColumnsList)
            {
                LabelsList.Add(new SimpleLabel
                {
                    HorizontalAlignment = StringAlignment.Far
                });
            }
        }
    }

    public void Update(IInvalidator invalidator, LiveSplitState state, float width, float height, LayoutMode mode)
    {
        if (Split != null)
        {
            UpdateAll(state);
            NeedUpdateAll = false;

            IsActive = (state.CurrentPhase is TimerPhase.Running or TimerPhase.Paused)
                && state.CurrentSplit == Split;

            Cache.Restart();
            Cache["Icon"] = Split.Icon;
            if (Cache.HasChanged)
            {
                FrameCount = Split.Icon == null ? 0 : Split.Icon.GetFrameCount(new FrameDimension(Split.Icon.FrameDimensionsList[0]));
            }

            Cache["DisplayIcon"] = DisplayIcon;
            Cache["SplitName"] = NameLabel.Text;
            Cache["IsActive"] = IsActive;
            Cache["IsSplitBehindCurrentSplit"] = IsSplitBehindCurrentSplit;
            Cache["IsHighlight"] = IsHighlight;
            Cache["IsSplitBehindHighlightSplit"] = IsSplitBehindHighlightSplit;
            Cache["NameColor"] = NameLabel.ForeColor.ToArgb();
            Cache["ColumnsCount"] = ColumnsList.Count();
            for (int index = 0; index < LabelsList.Count; index++)
            {
                SimpleLabel label = LabelsList[index];
                Cache["Columns" + index + "Text"] = label.Text;
                Cache["Columns" + index + "Color"] = label.ForeColor.ToArgb();
                if (index < ColumnWidths.Count)
                {
                    Cache["Columns" + index + "Width"] = ColumnWidths[index].width;
                }
            }

            if (invalidator != null && (Cache.HasChanged || FrameCount > 1))
            {
                invalidator.Invalidate(0, 0, width, height);
            }
        }
    }

    public void Dispose()
    {
    }
}
