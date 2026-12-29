# Trading Indicator Builder: a free Claude skill

This skill asks how you trade, shows you a plan, then builds your own all in one futures indicator for **TradingView** (Pine Script) or **NinjaTrader 8** (C#). You don't need to know how to code.

## Get it

1. Download [trading-indicator-builder.zip](../../raw/main/trading-indicator-builder.zip). Don't unzip it.
2. In Claude, turn on code execution under **Settings > Capabilities**.
3. Go to **Customize > Skills**, choose **Upload a skill**, and pick the zip.
4. Start a new chat and say: *I want my own all in one trading indicator. Can you help me set one up?*

Claude's own guide to skills: https://support.claude.com/en/articles/12512180-using-skills-in-claude

## What it asks you

- What kind of trader you are, and whether you use a prop firm
- Which market you trade, and when
- Your strategy, whether it's a well known one or your own
- Your stop, your target and what you want to see on the chart

## What you get

One indicator file with your entry rule, levels, alerts, a position size dashboard and a scorecard that counts how the rule did on past bars. It draws, counts and alerts. It never places orders.

## Please read

This is for education only and is not financial advice. Trading futures involves a substantial risk of loss and is not right for everyone. Scorecard results are hypothetical, and past results do not predict future ones. Test on a simulated account first, and check your prop firm's own rules. Not affiliated with Anthropic, TradingView or NinjaTrader.
