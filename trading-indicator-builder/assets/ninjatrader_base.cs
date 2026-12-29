// All-in-One Futures Indicator for NinjaTrader 8
// Built with the free "trading-indicator-builder" skill for Claude.
// Your entry rule + a scorecard that counts it, VWAP, moving averages, key levels, gaps, position size, alerts.
// Works on closed bars only. It draws and counts. It never places orders.
// Educational example. Test it on the Sim101 account first. Not financial advice.
#region Using declarations
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Windows.Media;
using System.Xml.Serialization;
using NinjaTrader.Cbi;
using NinjaTrader.Data;
using NinjaTrader.Gui;
using NinjaTrader.Gui.Chart;
using NinjaTrader.Gui.Tools;
using NinjaTrader.NinjaScript;
using NinjaTrader.NinjaScript.DrawingTools;
#endregion

public enum AioRule { RangeBreakout, VwapCross, EmaCross, MyOwnRule }
public enum AioStop { Atr, RangeMiddle, RangeOtherSide }
public enum AioDirection { Both, LongOnly, ShortOnly }

namespace NinjaTrader.NinjaScript.Indicators
{
    public class AllInOneFutures : Indicator
    {
        #region Engine (plain C#, no platform calls)
        // One closed bar at a time. Same rules as the TradingView version.
        public class AioEngine
        {
            // settings
            public AioRule Rule; public AioStop Stop; public AioDirection Direction;
            public int OpenT, CloseT, RangeMin, LastMins, FlatMins, AtrLen, Tf, Ema1, Ema2, Ema3;
            public double AtrMult, TargetR, MaxStop, CostPts;
            // values for the bar that just closed
            public double E1, E2, E3, AtrNow, Vwap = double.NaN, VwapDev = double.NaN;
            public double OrHigh = double.NaN, OrLow = double.NaN;
            public double PdHigh = double.NaN, PdLow = double.NaN, PdClose = double.NaN, OnHigh = double.NaN, OnLow = double.NaN;
            public bool OrReady, InRth, LongSignal, ShortSignal;
            // scorecard
            public int Trades, Wins; public double SumR, WinR, LossR, PeakR, WorstR;
            public List<double> Results = new List<double>();

            // the bar before this one
            double pO, pH, pL, pC, pE1, pE2, pVwap = double.NaN;
            bool pRth, didLong, didShort, rthSeen;
            int n; DateTime day = DateTime.MinValue;
            double rH = double.NaN, rL = double.NaN, rC = double.NaN, vS, pvS, ppvS;
            double rngH = double.NaN, rngL = double.NaN;
            int posSide, pendSide; double entry, stop, risk, target, pendStop;

            // ───── MY OWN RULE (Claude writes your rule here) ─────
            // Set these on the bar where your rule is met. Values for this bar: o h l c E1 E2 E3 Vwap AtrNow OrHigh OrLow PdHigh ...
            // Values for the bar before: pO pH pL pC pE1 pE2 pVwap
            void MyRule(double o, double h, double l, double c, out bool goLong, out bool goShort)
            {
                goLong = false;
                goShort = false;
            }

            void Finish(double price)
            {
                double r = (posSide * (price - entry) - CostPts) / risk;
                Trades++; if (r > 0) Wins++;
                WinR += Math.Max(r, 0); LossR += Math.Max(-r, 0); SumR += r;
                PeakR = Math.Max(PeakR, SumR); WorstR = Math.Max(WorstR, PeakR - SumR);
                Results.Add(r); posSide = 0;
            }

            public void Bar(DateTime start, double o, double h, double l, double c, double v)
            {
                int bs = start.Hour * 60 + start.Minute, be = bs + Tf, orEnd = OpenT + RangeMin;
                bool newDay = start.Date != day;
                InRth = bs >= OpenT && bs < CloseT;
                LongSignal = ShortSignal = false;
                // indicators
                n++;
                double tr = n == 1 ? h - l : Math.Max(h - l, Math.Max(Math.Abs(h - pC), Math.Abs(l - pC)));
                int w = Math.Min(n, AtrLen);
                AtrNow = ((w - 1) * AtrNow + tr) / w;
                E1 = n == 1 ? c : E1 + 2.0 / (Ema1 + 1) * (c - E1);
                E2 = n == 1 ? c : E2 + 2.0 / (Ema2 + 1) * (c - E2);
                E3 = n == 1 ? c : E3 + 2.0 / (Ema3 + 1) * (c - E3);
                if (InRth && (newDay || !pRth)) { vS = pvS = ppvS = 0; PdHigh = rH; PdLow = rL; PdClose = rC; rH = h; rL = l; rthSeen = true; }
                if (InRth)
                {
                    double tp = (h + l + c) / 3;
                    vS += v; pvS += tp * v; ppvS += tp * tp * v;
                    rH = Math.Max(rH, h); rL = Math.Min(rL, l); rC = c;
                }
                else
                {
                    if (rthSeen || double.IsNaN(OnHigh)) { OnHigh = h; OnLow = l; rthSeen = false; }
                    else { OnHigh = Math.Max(OnHigh, h); OnLow = Math.Min(OnLow, l); }
                    PdHigh = rH; PdLow = rL; PdClose = rC;
                }
                Vwap = InRth && vS > 0 ? pvS / vS : double.NaN;
                VwapDev = double.IsNaN(Vwap) ? double.NaN : Math.Sqrt(Math.Max(0, ppvS / vS - Vwap * Vwap));
                // a new day: nothing is held overnight
                if (newDay)
                {
                    if (posSide != 0) Finish(pC);
                    day = start.Date; rngH = rngL = double.NaN; OrReady = didLong = didShort = false; pendSide = 0;
                }
                // a signal on the last bar is entered at this bar's open
                if (pendSide != 0 && posSide == 0)
                {
                    double rk = pendSide * (o - pendStop);
                    if (rk > 0 && (MaxStop <= 0 || rk <= MaxStop))
                    {
                        posSide = pendSide; entry = o; stop = pendStop; risk = rk;
                        target = TargetR > 0 ? o + pendSide * rk * TargetR : double.NaN;
                    }
                }
                pendSide = 0;
                // exits: stop first, then target, then time
                if (posSide != 0)
                {
                    bool stopHit = posSide > 0 ? l <= stop : h >= stop;
                    bool tgtHit = !double.IsNaN(target) && (posSide > 0 ? h >= target : l <= target);
                    if (stopHit) Finish(posSide > 0 ? Math.Min(o, stop) : Math.Max(o, stop));
                    else if (tgtHit) Finish(target);
                    else if (be >= CloseT - FlatMins) Finish(c);
                }
                // opening range
                if (bs >= OpenT && bs < orEnd)
                {
                    rngH = double.IsNaN(rngH) ? h : Math.Max(rngH, h);
                    rngL = double.IsNaN(rngL) ? l : Math.Min(rngL, l);
                    OrReady = be >= orEnd;
                }
                OrHigh = rngH; OrLow = rngL;
                // look for an entry on this closed bar: one long try and one short try a day
                bool needRange = Rule == AioRule.RangeBreakout || Stop != AioStop.Atr;
                if (InRth && n > 1 && be <= OpenT + LastMins && (!needRange || (OrReady && bs >= orEnd)))
                {
                    bool up = false, down = false;
                    if (Rule == AioRule.RangeBreakout) { up = c > rngH; down = c < rngL; }
                    else if (Rule == AioRule.EmaCross) { up = E1 > E2 && pE1 <= pE2; down = E1 < E2 && pE1 >= pE2; }
                    else if (Rule == AioRule.VwapCross) { up = pRth && c > Vwap && pC <= pVwap; down = pRth && c < Vwap && pC >= pVwap; }
                    else MyRule(o, h, l, c, out up, out down);
                    int side = up && !didLong ? 1 : down && !didShort ? -1 : 0;
                    if (side > 0) didLong = true;
                    if (side < 0) didShort = true;
                    if (side != 0 && Direction != (side > 0 ? AioDirection.ShortOnly : AioDirection.LongOnly))
                    {
                        LongSignal = side > 0; ShortSignal = side < 0;
                        if (posSide == 0)
                        {
                            pendSide = side;
                            pendStop = Stop == AioStop.Atr ? c - side * AtrMult * AtrNow
                                     : Stop == AioStop.RangeMiddle ? (rngH + rngL) / 2 : (side > 0 ? rngL : rngH);
                        }
                    }
                }
                pO = o; pH = h; pL = l; pC = c; pE1 = E1; pE2 = E2; pVwap = Vwap; pRth = InRth;
            }

            public double StopPoints()
            {
                if (Stop == AioStop.Atr) return AtrMult * AtrNow;
                return OrReady ? (OrHigh - OrLow) * (Stop == AioStop.RangeMiddle ? 0.5 : 1.0) : double.NaN;
            }
        }
        #endregion

        private class Gap { public int Side, Bar; public double Top, Bottom; public string Tag; }

        private AioEngine eng;
        private TimeZoneInfo marketZone;
        private List<Gap> gaps;
        private bool goodChart;

        protected override void OnStateChange()
        {
            if (State == State.SetDefaults)
            {
                Name = "AllInOneFutures";
                Description = "Entry rule with a scorecard, VWAP, EMAs, key levels, gaps and position size. Draws and counts only, never places orders.";
                Calculate = Calculate.OnBarClose;
                IsOverlay = true;
                DisplayInDataBox = true;
                PaintPriceMarkers = false;
                IsSuspendedWhileInactive = false;

                // ───── SETTINGS (Claude edits these default values) ─────
                MarketTimeZone = "Eastern Standard Time";
                OpenTime = 930; CloseTime = 1600;
                Rule = AioRule.RangeBreakout;
                RangeMinutes = 30; ShowRange = true;
                LastEntryMinutes = 180; FlatMinutes = 15;
                Direction = AioDirection.Both;
                StopType = AioStop.Atr;
                AtrLength = 14; AtrSize = 2.0; TargetInR = 2.0; MaxStopPoints = 0; CostPoints = 1.2;
                ShowVwap = true; ShowBands = false; BandSize = 1.0;
                ShowEmas = true; EmaFast = 9; EmaMiddle = 21; EmaSlow = 200;
                ShowPreviousDay = true; ShowOvernight = true;
                ShowGaps = false; GapTicks = 20; GapsToKeep = 6;
                ShowDashboard = true; RiskMoney = 100; AlertsOn = true;

                AddPlot(new Stroke(Brushes.Teal, 2), PlotStyle.Hash, "RangeHigh");
                AddPlot(new Stroke(Brushes.IndianRed, 2), PlotStyle.Hash, "RangeLow");
                AddPlot(new Stroke(Brushes.Orange, 2), PlotStyle.Line, "Vwap");
                AddPlot(new Stroke(Brushes.Peru, 1), PlotStyle.Line, "VwapUpper");
                AddPlot(new Stroke(Brushes.Peru, 1), PlotStyle.Line, "VwapLower");
                AddPlot(new Stroke(Brushes.DeepSkyBlue, 1), PlotStyle.Line, "EmaFastLine");
                AddPlot(new Stroke(Brushes.RoyalBlue, 1), PlotStyle.Line, "EmaMiddleLine");
                AddPlot(new Stroke(Brushes.MediumPurple, 1), PlotStyle.Line, "EmaSlowLine");
                AddPlot(new Stroke(Brushes.Gray, 1), PlotStyle.Hash, "PreviousHigh");
                AddPlot(new Stroke(Brushes.Gray, 1), PlotStyle.Hash, "PreviousLow");
                AddPlot(new Stroke(Brushes.DimGray, 1), PlotStyle.Hash, "PreviousClose");
                AddPlot(new Stroke(Brushes.Orchid, 1), PlotStyle.Hash, "OvernightHigh");
                AddPlot(new Stroke(Brushes.Orchid, 1), PlotStyle.Hash, "OvernightLow");
            }
            else if (State == State.DataLoaded)
            {
                marketZone = TimeZoneInfo.FindSystemTimeZoneById(MarketTimeZone);
                gaps = new List<Gap>();
                goodChart = BarsPeriod.BarsPeriodType == BarsPeriodType.Minute && RangeMinutes % BarsPeriod.Value == 0;
                eng = new AioEngine
                {
                    Rule = Rule, Stop = StopType, Direction = Direction, Tf = BarsPeriod.Value,
                    OpenT = OpenTime / 100 * 60 + OpenTime % 100, CloseT = CloseTime / 100 * 60 + CloseTime % 100,
                    RangeMin = RangeMinutes, LastMins = LastEntryMinutes, FlatMins = FlatMinutes,
                    AtrLen = AtrLength, AtrMult = AtrSize, TargetR = TargetInR, MaxStop = MaxStopPoints, CostPts = CostPoints,
                    Ema1 = EmaFast, Ema2 = EmaMiddle, Ema3 = EmaSlow
                };
            }
        }

        protected override void OnBarUpdate()
        {
            if (!goodChart)
            {
                if (CurrentBar == 0)
                    Draw.TextFixed(this, "aio", "All-in-One Futures needs a minute chart that divides into " + RangeMinutes + " minutes", TextPosition.TopRight);
                return;
            }
            // NinjaTrader stamps a bar at its end, in the time zone chosen in Tools > Options
            DateTime end = TimeZoneInfo.ConvertTime(Time[0], NinjaTrader.Core.Globals.GeneralOptions.TimeZoneInfo, marketZone);
            eng.Bar(end.AddMinutes(-BarsPeriod.Value), Open[0], High[0], Low[0], Close[0], Volume[0]);

            if (ShowRange && eng.OrReady && eng.InRth) { Values[0][0] = eng.OrHigh; Values[1][0] = eng.OrLow; }
            if (ShowVwap && !double.IsNaN(eng.Vwap))
            {
                Values[2][0] = eng.Vwap;
                if (ShowBands) { Values[3][0] = eng.Vwap + BandSize * eng.VwapDev; Values[4][0] = eng.Vwap - BandSize * eng.VwapDev; }
            }
            if (ShowEmas) { Values[5][0] = eng.E1; Values[6][0] = eng.E2; Values[7][0] = eng.E3; }
            if (ShowPreviousDay && !double.IsNaN(eng.PdHigh)) { Values[8][0] = eng.PdHigh; Values[9][0] = eng.PdLow; Values[10][0] = eng.PdClose; }
            if (ShowOvernight && !double.IsNaN(eng.OnHigh)) { Values[11][0] = eng.OnHigh; Values[12][0] = eng.OnLow; }

            if (eng.LongSignal) Draw.TriangleUp(this, "aioL" + CurrentBar, true, 0, Low[0] - 6 * TickSize, Brushes.Teal);
            if (eng.ShortSignal) Draw.TriangleDown(this, "aioS" + CurrentBar, true, 0, High[0] + 6 * TickSize, Brushes.IndianRed);
            if (AlertsOn && State == State.Realtime && (eng.LongSignal || eng.ShortSignal))
                Alert("aioAlert", Priority.High, Instrument.FullName + (eng.LongSignal ? ": long" : ": short") + " entry rule met on a closed bar",
                      NinjaTrader.Core.Globals.InstallDir + @"\sounds\Alert1.wav", 10, Brushes.Black, Brushes.White);

            if (ShowGaps) UpdateGaps();
            if (ShowDashboard) UpdateDashboard();
        }

        private void UpdateGaps()
        {
            if (CurrentBar < 3) return;
            double need = GapTicks * TickSize;
            if (Low[0] - High[2] >= need) gaps.Add(new Gap { Side = 1, Bar = CurrentBar - 1, Top = Low[0], Bottom = High[2], Tag = "aioGU" + CurrentBar });
            if (Low[2] - High[0] >= need) gaps.Add(new Gap { Side = -1, Bar = CurrentBar - 1, Top = Low[2], Bottom = High[0], Tag = "aioGD" + CurrentBar });
            for (int i = gaps.Count - 1; i >= 0; i--)
            {
                Gap g = gaps[i];
                bool done = g.Side > 0 ? Close[0] < g.Bottom : Close[0] > g.Top;   // price closed all the way through
                if (done || gaps.Count - i > GapsToKeep) { RemoveDrawObject(g.Tag); gaps.RemoveAt(i); continue; }
                Brush b = g.Side > 0 ? Brushes.Teal : Brushes.IndianRed;
                Draw.Rectangle(this, g.Tag, false, CurrentBar - g.Bar, g.Top, 0, g.Bottom, Brushes.Transparent, b, 15);
            }
        }

        private void UpdateDashboard()
        {
            CultureInfo ci = CultureInfo.InvariantCulture;
            int t = eng.Trades;
            double pts = eng.StopPoints();
            string size = double.IsNaN(pts) || pts <= 0 ? "-" : Math.Floor(RiskMoney / (pts * Instrument.MasterInstrument.PointValue)).ToString("0", ci);
            if (size == "0") size = "0, stop too wide";
            string text = "SCORECARD  " + Rule + ", " + Direction
                + "\nTrades on this chart   " + t + (t < 30 ? "   TOO FEW TRADES" : t < 100 ? "   early, keep collecting" : "   100+ trades")
                + "\nAverage R   " + (t > 0 ? (eng.SumR / t).ToString("+0.00;-0.00", ci) + "R" : "-")
                + "\nTotal after costs   " + (t > 0 ? eng.SumR.ToString("+0.0;-0.0", ci) + "R" : "-")
                + "\nWinners   " + (t > 0 ? (100.0 * eng.Wins / t).ToString("0", ci) + "%" : "-")
                + "\nProfit factor   " + (eng.LossR > 0 ? (eng.WinR / eng.LossR).ToString("0.00", ci) : "-")
                + "\nWorst drop   " + eng.WorstR.ToString("0.0", ci) + "R"
                + "\nRisk per contract   " + (double.IsNaN(pts) ? "waiting for the range" : pts.ToString("0.0", ci) + " pts")
                + "\nSize for " + RiskMoney.ToString("0", ci) + " risk   " + size
                + "\nHypothetical, past data, not a prediction";
            Draw.TextFixed(this, "aio", text, TextPosition.TopRight, Brushes.WhiteSmoke, new SimpleFont("Arial", 12), Brushes.Transparent, Brushes.Black, 75);
        }

        #region Properties
        [NinjaScriptProperty, Display(Name = "Market time zone", Order = 1, GroupName = "1. Session")]
        public string MarketTimeZone { get; set; }
        [NinjaScriptProperty, Range(0, 2359), Display(Name = "Open (HHMM)", Order = 2, GroupName = "1. Session")]
        public int OpenTime { get; set; }
        [NinjaScriptProperty, Range(0, 2359), Display(Name = "Close (HHMM)", Order = 3, GroupName = "1. Session")]
        public int CloseTime { get; set; }

        [NinjaScriptProperty, Display(Name = "Entry rule", Order = 1, GroupName = "2. Entry rule and scorecard")]
        public AioRule Rule { get; set; }
        [NinjaScriptProperty, Range(1, 120), Display(Name = "Opening range length (minutes)", Order = 2, GroupName = "2. Entry rule and scorecard")]
        public int RangeMinutes { get; set; }
        [NinjaScriptProperty, Display(Name = "Show the opening range", Order = 3, GroupName = "2. Entry rule and scorecard")]
        public bool ShowRange { get; set; }
        [NinjaScriptProperty, Range(5, 1440), Display(Name = "Last entry, minutes after the open", Order = 4, GroupName = "2. Entry rule and scorecard")]
        public int LastEntryMinutes { get; set; }
        [NinjaScriptProperty, Range(0, 600), Display(Name = "Close test trades, minutes before the close", Order = 5, GroupName = "2. Entry rule and scorecard")]
        public int FlatMinutes { get; set; }
        [NinjaScriptProperty, Display(Name = "Direction", Order = 6, GroupName = "2. Entry rule and scorecard")]
        public AioDirection Direction { get; set; }
        [NinjaScriptProperty, Display(Name = "Stop", Order = 7, GroupName = "2. Entry rule and scorecard")]
        public AioStop StopType { get; set; }
        [NinjaScriptProperty, Range(1, 200), Display(Name = "ATR length", Order = 8, GroupName = "2. Entry rule and scorecard")]
        public int AtrLength { get; set; }
        [NinjaScriptProperty, Range(0.1, 50), Display(Name = "ATR stop size", Order = 9, GroupName = "2. Entry rule and scorecard")]
        public double AtrSize { get; set; }
        [NinjaScriptProperty, Range(0, 50), Display(Name = "Target in R (0 = none)", Order = 10, GroupName = "2. Entry rule and scorecard")]
        public double TargetInR { get; set; }
        [NinjaScriptProperty, Range(0, 100000), Display(Name = "Skip if risk is over (points, 0 = off)", Order = 11, GroupName = "2. Entry rule and scorecard")]
        public double MaxStopPoints { get; set; }
        [NinjaScriptProperty, Range(0, 1000), Display(Name = "Round trip cost (points)", Order = 12, GroupName = "2. Entry rule and scorecard")]
        public double CostPoints { get; set; }

        [NinjaScriptProperty, Display(Name = "Show VWAP", Order = 1, GroupName = "3. VWAP and moving averages")]
        public bool ShowVwap { get; set; }
        [NinjaScriptProperty, Display(Name = "Show VWAP bands", Order = 2, GroupName = "3. VWAP and moving averages")]
        public bool ShowBands { get; set; }
        [NinjaScriptProperty, Range(0.1, 10), Display(Name = "Band size (standard deviations)", Order = 3, GroupName = "3. VWAP and moving averages")]
        public double BandSize { get; set; }
        [NinjaScriptProperty, Display(Name = "Show moving averages", Order = 4, GroupName = "3. VWAP and moving averages")]
        public bool ShowEmas { get; set; }
        [NinjaScriptProperty, Range(1, 2000), Display(Name = "Fast EMA", Order = 5, GroupName = "3. VWAP and moving averages")]
        public int EmaFast { get; set; }
        [NinjaScriptProperty, Range(1, 2000), Display(Name = "Middle EMA", Order = 6, GroupName = "3. VWAP and moving averages")]
        public int EmaMiddle { get; set; }
        [NinjaScriptProperty, Range(1, 2000), Display(Name = "Slow EMA", Order = 7, GroupName = "3. VWAP and moving averages")]
        public int EmaSlow { get; set; }

        [NinjaScriptProperty, Display(Name = "Previous day high, low, close", Order = 1, GroupName = "4. Key levels")]
        public bool ShowPreviousDay { get; set; }
        [NinjaScriptProperty, Display(Name = "Overnight high and low", Order = 2, GroupName = "4. Key levels")]
        public bool ShowOvernight { get; set; }

        [NinjaScriptProperty, Display(Name = "Show fair value gaps", Order = 1, GroupName = "5. Fair value gaps")]
        public bool ShowGaps { get; set; }
        [NinjaScriptProperty, Range(1, 10000), Display(Name = "Smallest gap (ticks)", Order = 2, GroupName = "5. Fair value gaps")]
        public int GapTicks { get; set; }
        [NinjaScriptProperty, Range(1, 100), Display(Name = "Newest gaps to keep", Order = 3, GroupName = "5. Fair value gaps")]
        public int GapsToKeep { get; set; }

        [NinjaScriptProperty, Display(Name = "Show dashboard", Order = 1, GroupName = "6. Dashboard and position size")]
        public bool ShowDashboard { get; set; }
        [NinjaScriptProperty, Range(1, 1000000), Display(Name = "Money at risk per trade", Order = 2, GroupName = "6. Dashboard and position size")]
        public double RiskMoney { get; set; }
        [NinjaScriptProperty, Display(Name = "Alerts", Order = 3, GroupName = "6. Dashboard and position size")]
        public bool AlertsOn { get; set; }
        #endregion
    }
}
