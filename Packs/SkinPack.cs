namespace SkinTool
{
    /// <summary>A folder in Skins: skin.txt and the edited sheets in textures.</summary>
    public sealed class SkinPack
    {
        public string Id, Name, Description, Folder;
        public CharacterName Character;
        public int BaseSkin;       // the game skin it is drawn over; for a pet, the game pet's number
        public bool Pet;
        public string Crop;        // optional "x,y,width,height" of the codex popup's view of illustration.png
    }
}
