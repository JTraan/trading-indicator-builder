# Install steps

## TradingView

1. Open any chart, then open the **Pine Editor**.
2. Delete what is in the editor and paste the whole file.
3. Press **Save**, give it a name, then press **Add to chart**.
4. Set the chart to the bar size from the plan. For overnight levels, turn on extended hours.
5. To change something later, open the indicator's settings with the gear icon.
6. For alerts, create an alert, choose this indicator, then pick **Long signal** or **Short signal**.

## NinjaTrader 8

1. In the Control Center open **New > NinjaScript Editor**.
2. Right-click the **Indicators** folder, choose **New Indicator**, and click through to the end with the name `AllInOneFutures`.
3. Delete everything in the new file and paste the whole file.
4. Press **F5** to compile. A sound plays when it works. Errors show at the bottom.
5. Open a chart, right-click it, choose **Indicators**, and add `AllInOneFutures`.
6. In the chart's Data Series, set enough days to load, so the scorecard has trades to count.

Test on the **Sim101** account first.
