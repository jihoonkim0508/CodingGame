Balance runs: GameData/Balance.md holds the monster table; tune it there, then
  BALANCE_ONLY=1 BALANCE_REPORT=1 dotnet run --project Tests/Defense/Defense.Check.csproj   (BALANCE_DETAIL=1: damage per role)
Tests/Defense/BalanceField.txt holds the runner's FIELD lines (road and robot spots) the table is played on; copy them again
from a RunStage* log when the lessons place robots differently.
