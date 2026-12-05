using System;

namespace AngelPet.Core;

/// <summary>Pet speech lines. {0} = pet's name.</summary>
public static class Lines
{
    static readonly Random R = new();

    public static string Pick(string name, params string[] options) =>
        string.Format(options[R.Next(options.Length)], name);

    public static readonly string[] Hello =
    {
        "{0} is here! I missed you so much ♥",
        "Woof! {0} came back to play ♥",
        "Look, {0} has wings now! Look look look!",
    };
    public static readonly string[] Greet =
    {
        "You're back! You're back! ♥",
        "{0} waited for you forever!",
        "Woof woof! Missed you sooo much!",
    };
    public static readonly string[] Hungry = { "{0} is hungry...", "My bowl is empty...", "Feed {0} please?" };
    public static readonly string[] Thirsty = { "{0} is so thirsty...", "The water bowl is dry..." };
    public static readonly string[] Lonely = { "Play with {0}, please...", "Hey, look at {0}...", "{0} feels a little lonely..." };
    public static readonly string[] Ate = { "Yummy! Thank you ♥", "My tummy is so full!", "Nom nom, delicious!" };
    public static readonly string[] Treat = { "Treat! Treat! For {0}?", "Woof! Is that for {0}?", "It smells sooo good!" };
    public static readonly string[] GotTreat = { "Best treat ever ♥", "Can I have one more?", "{0} loves you the most!" };
    public static readonly string[] Fetch = { "Throw it! Throw it!", "Again! Again!", "{0} got it!" };
    public static readonly string[] Pet = { "That feels so good ♥", "Scratch right there...", "Hehe, that tickles!" };
    public static readonly string[] Boop = { "Woof!", "Hmm?", "Woof woof!" };
    public static readonly string[] Sleepy = { "So sleepy...", "{0} is taking a little nap..." };
    public static readonly string[] Hide = { "Bet you can't find {0}!", "Shh... {0} is hiding...", "{0} is invisible now!" };
    public static readonly string[] Found = { "Peekaboo!", "You found me!", "Hehe!" };
    public static readonly string[] Home = { "{0} is going home!", "Home time!" };
    public static readonly string[] Cushion = { "Phew! Thanks for the cushion!", "Boing boing!", "That was high!" };
    public static readonly string[] Window = { "It's so high up here!", "{0} is going for a walk!", "Looking down makes me dizzy..." };
    public static readonly string[] Paw = { "Shake paws!", "Is {0} a good dog?", "Treat for {0}?" };
    public static readonly string[] Sneeze = { "Achoo!", "Ah-choo!" };
    public static readonly string[] Morning = { "Good morning! Let's run!", "It's morning! Time to play!" };
    public static readonly string[] Night = { "It's late, go to bed soon...", "{0} is getting sleepy..." };
    public static readonly string[] Update = { "A new version is here! Click my house ♥", "Psst... {0} has an update! Check the house!" };
    public static readonly string[] Coat = { "{0} is wearing a warm coat!", "Brrr, good thing I have my coat!" };
}
