using System;
using UnityEngine;
using Verse;

namespace DoorsExpanded
{
    public class DoorsExpandedSettings : ModSettings
    {
        public TLogLevel logLevel;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref logLevel, nameof(logLevel), TLogLevel.Normal);
        }
    }

    public class DoorsExpandedMod : Mod
    {
        public static DoorsExpandedSettings Settings { get; private set; }

        public DoorsExpandedMod(ModContentPack content) : base(content)
        {
            //HarmonyPatches.EarlyPatches(); Removed in 1.5
            Settings = GetSettings<DoorsExpandedSettings>();
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            var listing = new Listing_Standard();
            listing.Begin(inRect);
            Text.Font = GameFont.Medium;
            listing.Label("DoorsExpanded_logLevel".Translate());
            Text.Font = GameFont.Small;
            foreach (TLogLevel logLevel in typeof(TLogLevel).GetEnumValues())
            {
                if (listing.RadioButton(LogLevelLabel(logLevel), Settings.logLevel == logLevel, tabIn: 10f))
                    Settings.logLevel = logLevel;
            }
            listing.End();
        }

        static TaggedString LogLevelLabel(TLogLevel logLevel) => logLevel switch
        {
            TLogLevel.Normal => "DoorsExpanded_logLevel_Normal".Translate(),
            TLogLevel.Debug => "DoorsExpanded_logLevel_Debug".Translate(),
            TLogLevel.StackTrace => "DoorsExpanded_logLevel_StackTrace".Translate(),
            _ => throw new ArgumentOutOfRangeException(nameof(logLevel), logLevel, null),
        };

        public override string SettingsCategory()
        {
            return "DoorsExpanded".Translate();
        }
    }
}
