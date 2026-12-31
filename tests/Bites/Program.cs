using RoamingFishPreviews;

static void Check(bool value, string description)
{
    if (!value) throw new InvalidOperationException(description);
}

var rng = new Random(821);
Check(new BiteSequence(rng, -3, 0).Total == 1, "Lower bound");
Check(new BiteSequence(rng, 9, 15).Total == 4, "Upper bound");
Check(new BiteSequence(rng, 3, 1).Total == 3, "Reversed range");
int[] totals = new int[4];
for (int cast = 0; cast < 10000; cast++)
{
    var bites = new BiteSequence(rng, 1, 4);
    totals[bites.Total - 1]++;
    float now = 0f;
    int triggers = 0;
    while (bites.Waiting)
    {
        float interval = 0.45f + 3f * rng.NextSingle();
        float timer = 0f;
        while (timer < interval)
        {
            float contact = bites.Contact(timer, interval, now, 0.78f);
            Check(contact >= 0 && contact <= 1, "Position out of range");
            Check(contact == bites.Contact(timer, interval, now, 0.78f), "Pause moved fish");
            float dt = rng.Next(1, 70) / 1000f;
            now += dt;
            timer += dt;
        }

        // Model the stock branch on this build, including the cap and first roll.
        int count = bites.StrikeCount;
        int roll = count == 0 ? 100 : rng.Next(100);
        int odds = rng.Next(100);
        if (++triggers > 4) throw new Exception("Escaped strike cap");
        if (roll > odds && count < 4)
        {
            bites.ObserveStrike();
            Check(bites.Contact(0, 1, now, .78f) == 1, "No contact on strike");
            now += .15f;
            Check(bites.Contact(0, 1, now, .78f) == 1, "Backed off before splash");
            if (cast % 2 == 0)
            {
                bites.Splash(now);
                bites.Splash(now + .18f);
                Check(bites.Contact(0, 1, now + .32f, .78f) == 0, "Repeated effect reset recoil");
            }
            else
            {
                bites.Contact(.016f, 1, now, .78f);
                Check(bites.Contact(.34f, 1, now + .32f, .78f) == 0, "No fallback recoil");
            }
            now += .45f;
        }
        else bites.Commit();
    }
    Check(triggers == bites.Total && bites.Taps == triggers - 1, "Extra splashes");
    Check(!bites.Missed(0, .01f), "Premature escape while waiting for animation");
    Check(bites.Contact(0, 1, now, .78f) == 1, "Final contact");
    Check(bites.OpenWindow() && !bites.OpenWindow(), "Reopened window");
    Check(!bites.Missed(0, 0) && !bites.Missed(.5f, .05f), "Escaped during pause or live window");
    if (cast % 2 == 0)
    {
        bites.StartBattle();
        Check(bites.Hooked && !bites.Missed(0, .016f), "Last-frame press treated as timeout");
    }
    else Check(bites.Missed(0, .016f), "No escape on timer reset");
}
Check(totals.All(t => t > 2200 && t < 2800), "Skewed distribution");
var single = new BiteSequence(rng, 1, 1);
Check(single.StrikeCount == 4 && single.Contact(.2f, 1, 10, .78f) == 0, "Early contact");
float lunge = single.Contact(.85f, 1, 10, .78f);
Check(lunge is > 0 and < 1 && single.Contact(.85f, 1, 20, .78f) == lunge, "Lunge drifted off rod clock");
Check(single.Contact(1, 1, 21, .78f) == 1, "Missed contact at threshold");
Console.WriteLine($"PASS 10,000 simulated casts. Counts for 1 to 4 splashes = {string.Join(", ", totals)}");
