namespace HARTModPack.Core
{
    public static class ButtonCaptions
    {
        public const string ApplyLabelKey = "hardmode_series_apply";
        public const string RestoreLabelKey = "hardmode_series_restore";
        public const string CompareLabelKey = "hardmode_series_compare";
        public const string ApplyKey = "hartmodpack_button_apply";
        public const string RestoreKey = "hartmodpack_button_restore";
        public const string CompareKey = "hartmodpack_button_compare";

        public static string KeyFor(string label)
        {
            if (label == ApplyLabelKey) return ApplyKey;
            if (label == RestoreLabelKey) return RestoreKey;
            if (label == CompareLabelKey) return CompareKey;
            if (label == LocaleKeys.CheckAgain) return LocaleKeys.CheckAgain;
            return null;
        }
    }
}
