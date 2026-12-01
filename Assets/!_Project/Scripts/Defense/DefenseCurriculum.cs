namespace CodingGame.Defense
{
    // The campaign's lessons (each wave's topic, goal, clear rewards and coins) come from GameData/Award.md through
    // GameDataApply into the campaign asset; there is no default curriculum in code (the old Create() table described an
    // earlier game and was what a progression without lessons silently fell back to).
    public static class DefenseCurriculum
    {
        public const int StageCount = 4;
    }
}
