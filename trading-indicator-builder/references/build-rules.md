# Build rules

Both base files hold the same features and count trades in exactly the same way. Keep it that way: change settings, and only change logic inside the MY OWN RULE block.

## Where the answers go

| Answer | TradingView setting | NinjaTrader setting |
|---|---|---|
| Market hours | `TZ`, `openHour`, `openMin`, `closeHour`, `closeMin` | `MarketTimeZone`, `OpenTime`, `CloseTime` |
| Strategy | `rule` | `Rule` |
| Opening range length | `orMinutes` | `RangeMinutes` |
| Last entry, forced exit | `lastMins`, `flatMins` | `LastEntryMinutes`, `FlatMinutes` |
| Long, short or both | `direction` | `Direction` |
| Stop | `stopMode`, `atrLen`, `atrMult` | `StopType`, `AtrLength`, `AtrSize` |
| Take profit | `targetR` | `TargetInR` |
| Fees and slippage, in points | `costPts` | `CostPoints` |
| Money at risk | `riskUSD` | `RiskMoney` |
| What to show | `showORB` `showVWAP` `showBands` `showEMA` `showPrev` `showON` `showFVG` `showDash` | `ShowRange` `ShowVwap` `ShowBands` `ShowEmas` `ShowPreviousDay` `ShowOvernight` `ShowGaps` `ShowDashboard` |

The default numbers are generic starting values, not a recommended strategy. Say so.

- `costPts` of 1.2 suits a micro Nasdaq future. Work it out again for any other market: round trip fees divided by the value of one point, plus slippage.
- NinjaTrader uses Windows time zone names: New York is `Eastern Standard Time`, Chicago is `Central Standard Time`, London is `GMT Standard Time`.
- Markets open around the clock (crypto): open 00:00, close 24:00 is not allowed in the settings, so use 23:59 in TradingView and 2359 in NinjaTrader.
- The bar size must divide into the opening range length. A 30 minute range works on 1, 2, 3, 5, 10 or 15 minute charts.
- Overnight levels need a chart that shows extended hours.

## Writing MY OWN RULE

TradingView: set `myLong` and `myShort`. NinjaTrader: set `goLong` and `goShort` inside `MyRule`. Then set the entry rule default to "My own rule" / `AioRule.MyOwnRule`.

- Use closed bars only. Never use a value from a later bar, `request.security` with lookahead, or anything that changes after the bar closes.
- Values ready to use:
  - TradingView: `open high low close`, any of them with `[1]` for the bar before, `ema1 ema2 ema3 vwapNow atrNow pdHigh pdLow pdClose onHigh onLow`, and `orHigh orLow` once `orReady` is true
  - NinjaTrader: `o h l c` for this bar, `pO pH pL pC pE1 pE2 pVwap` for the bar before, `E1 E2 E3 Vwap AtrNow PdHigh PdLow PdClose OnHigh OnLow`, and `OrHigh OrLow` once `OrReady` is true
- In TradingView, call `ta.` functions on their own line outside any `if`, so they run on every bar.
- The scorecard allows one long try and one short try a day. If their plan allows more, tell them it counts the first of each.

Examples, TradingView:

- Previous day high break: `bool myLong = close > pdHigh and close[1] <= pdHigh`
- Trend pullback: `bool myLong = ema1 > ema2 and low <= ema1 and close > ema1 and close > open`

The same examples, NinjaTrader:

- `goLong = c > PdHigh && pC <= PdHigh;`
- `goLong = E1 > E2 && l <= E1 && c > E1 && c > o;`

## Swing traders

The scorecard is made for trades that open and close the same day. For daily charts or trades held overnight, keep the averages and levels, turn off the opening range, VWAP and dashboard, and say why.

## Pine Script v6 traps

- A `bool` can never be `na`, and `nz()` does not accept a `bool`.
- `plot()` cannot sit inside an `if`. Use `plot(condition ? value : na)`.
- A continued line must not be indented by a multiple of four spaces. Long single lines are safer.
- `:=` changes an existing variable, `=` creates a new one.

## NinjaScript traps

- The class name, the file name and `Name` must match. Rename all three together.
- Keep `Calculate.OnBarClose`.
- Do not write the "NinjaScript generated code" region. NinjaTrader adds it.
- Two files must not declare the same enum. For a second indicator, rename `AioRule`, `AioStop` and `AioDirection` too.
