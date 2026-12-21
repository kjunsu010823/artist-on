using System;

namespace MusicTycoon.Features.Hub.EditorTools
{
    // Deterministic checks for the request queue and display cursor. No scene, account or network.
    public static class HudEventChecks
    {
        public static void Run()
        {
            int checks = 0;
            void Require(bool pass, string subject)
            {
                if (!pass) throw new InvalidOperationException("HUD event check failed: " + subject);
                checks++;
            }

            var read = new HudReadRequest();
            Require(!read.Take(0), "no event");
            read.Request();
            read.Request();
            Require(read.Take(0) && !read.Take(0), "coalesced login");
            Require(!read.Take(15) && !read.Take(60) && !read.Take(86400), "no idle polling");
            read.Request();
            Require(read.Take(86400), "resume");
            read.Request();
            read.Request();
            read.Failed(86401);
            Require(read.Take(86401) && !read.Pending, "new action supersedes failed read");
            read.Failed(86401);
            Require(!read.Take(86401.5) && read.Take(86402), "first retry");
            read.Failed(86402);
            Require(!read.Take(86405) && read.Take(86406), "second retry");
            read.Failed(86406);
            Require(!read.Take(99999), "bounded retries");
            read.Request();
            Require(read.Take(99999), "event after outage");

            var jobs = new[] { new HubActivity { kind = "GIG" }, new HubActivity { kind = "PRODUCTION", done = true } };
            Require(HubHudState.NeedsReconciliation("GIG_DONE", jobs), "pending gig completed");
            Require(!HubHudState.NeedsReconciliation("GIG_DONE", Array.Empty<HubActivity>()), "gig already paid");
            Require(!HubHudState.NeedsReconciliation("PRODUCTION_DONE", jobs), "recording already completed");
            Require(HubHudState.NeedsReconciliation("AUCTION_WON", null), "external roster change");
            Require(!HubHudState.NeedsReconciliation("AUCTION_OPEN", null), "broadcast has no wallet effect");

            var income = new HubIdleIncome
            {
                goldPerMinute = 558, secondsToTick = 1, workTicks = 25, working = true,
                supportTicks = 2880, dailyBill = 100000
            };
            Require(IdleEstimate.Create(null, 600, 0) == null, "legacy server");
            Require(IdleEstimate.Create(new HubIdleIncome(), 600, 0) == null, "missing tick");
            var wallet = IdleEstimate.Create(income, 0, 29);
            Require(wallet.At(29.99) == 0 && wallet.At(30) == 245, "partial first tick");
            Require(wallet.At(30) == 245 && wallet.At(60) == 489, "same tick and bill carry");
            Require(wallet.At(125 * 30) == 125 * 279 - 125 * 100000 / 2880, "initial stamina");
            Require(wallet.At(133 * 30) == 125 * 279 - 133 * 100000 / 2880, "eight recovery ticks");
            Require(wallet.At(134 * 30) == 126 * 279 - 134 * 100000 / 2880, "first tick after rest");
            Require(income.workTicks == 25 && income.supportTicks == 2880, "server input unchanged");
            long cap = wallet.At(30 * 86400);
            Require(cap > 0 && wallet.At(31 * 86400) == cap, "offline cap");
            income.working = false;
            var paused = IdleEstimate.Create(income, 500000, 29);
            Require(paused.At(86400) == 400000 && paused.At(172800) == 210000, "support expires during pause");
            income.working = true;
            income.workTicks = 0;
            income.restTicks = 1;
            income.supportTicks = 1;
            var low = IdleEstimate.Create(income, 2, 29);
            Require(low.At(30) == 0 && low.At(60) == 213, "unpaid bill never consumes later income");
            Require(HubHudState.QuoteBalance(0, 0, 245) == 245, "estimated income permits a quote");
            Require(HubHudState.QuoteBalance(50, 600, 845) == 50, "newer debit wins");
            Require(HubHudState.QuoteBalance(1000, 600, 845) == 1000, "newer credit wins");
            Console.WriteLine("HUD event checks passed: " + checks);
        }
    }
}
