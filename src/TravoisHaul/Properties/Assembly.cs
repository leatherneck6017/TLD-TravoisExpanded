using MelonLoader;

[assembly: MelonInfo(typeof(TravoisHaul.TravoisHaulMod), "Travois Haul", "1.0.2", "leatherneck6017")]
[assembly: MelonGame("Hinterland", "TheLongDark")]
// ModSettings has to load first so its settings page can be created
[assembly: MelonAdditionalDependencies("ModSettings")]
