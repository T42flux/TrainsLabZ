"""Verify a no-limit MOSpeedboard reaches normal Save and F2 without a restriction."""

import sys
from pathlib import Path

from raw_classic_trackside_window98 import replace, source


source = replace(source, '"Test Yard Limit Board"', '"Authored Crossing Board"')
before = source.index("                if (item.Key.Content == 197172)\n")
after = source.index("                if (item.Key.Content != 197173) continue;", before)
source = source[:before] + '''                if (item.Key.Content == 197172)
                {
                    var nativeSession = (NativeNormalSession)Get(window, "_nativeSession")!;
                    string missingSpeedAlias = $"speedboard:native:route:{item.Actor.Id}";
                    bool absent = !nativeSession.SpeedboardLimits.ContainsKey(missingSpeedAlias) &&
                        NativeSpeedboards.Load(tracksideDriver.Assets).All(row => row.Id != missingSpeedAlias);
                    check("Legacy no-limit board stays an attached drawable and carries no Driver restriction",
                        absent && framePreserved && drawn, new { item.Actor.Id, absent, item.Position });
                }
''' + source[after:]


if __name__ == "__main__":
    with Path(sys.argv[1]).open("x", encoding="utf-8") as output:
        output.write(source)
