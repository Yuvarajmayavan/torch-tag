// The end of the story, when the squad stands in the player's own room: their voices are no longer on a radio (tools/voice
// gives the lines of this file the sound of a room). Same letters as in Story.cs; K is Kanmani's old recording.
namespace TorchTag
{
    public static partial class Story
    {
        static Line K(string t) => new Line(8, t);
        // half of its health is gone, and somebody runs up the stairs
        static Line[] Arrival => new[]
        {
            Do("squad", 1.5f), Y("Seven! That noise on your stairs? That is us!"), A("Ten minutes, boss?"), Y("I said ten minutes. I never said which ten."), Do("volley", .8f),
            P("For eighteen families. Fire!").If("major", 2), Do("unveil", 1.2f).If("major", 2),
            O("One man short, seven.").If("major", 1), Do("hunters", .3f).If("major", 1),
        };
        // the iron body is on its knees
        static Line[] Knees => new[]
        {
            Do("kneel", 3.0f), N("The signal under your floor... it is a root. A murungai tree stood here, before this house. They cut it down to build your room."),
            O("I thought my king was the boy with the computer. It was you, seven. You carried me all night, and never said one word."), Do("silence", .6f),
        };
        static Line LastQuestion => O("Last question. A spirit had a tree. A man cut it down and built a room. Now both of them stand in it, tired. Whose room is it?");
        static Line[] MyRoom => new[]
        {
            O("A true answer. Then finish the tale, seven. But first, I made a promise."), Do("silence", .5f), K("Appa, where are you? Come fast. I kept the best one for you."), Do("cover", 2.2f),
            Do("lastshot"), Do("silence", 2.4f), V("It is gone. Four crore homes just went quiet."), N("Then why do I feel sad?"), Do("silence", .8f),
            P("Can you... play her voice once more?").If("major", 2), V("It was the only copy, sir. I am sorry.").If("major", 2), Y("Then tell us about her. We have ten minutes.").If("major", 2), Do("silence", .8f),
            Do("sunrise", 2.0f), A("Filter coffee. Hot sweets. Happy Deepavali, Seven. Have you eaten?"), Do("silence", .8f), Y("Seven... look at the floor."), Do("leaf", 6.5f),
        };
        static Line[] YourTree => new[]
        {
            Do("silence", .6f), O("Nobody ever gave me that answer."), Do("goldopen", 1.8f), Do("stand", 2.6f), O("For the old man. I made a promise. This one he can keep."),
            Y("Give him back his radio. He should hear this.").If("major", 1), K("Appa, where are you? Come fast. I kept the best one for you."), Do("cover", 2.6f),
            O("And one gift for you, seven. I opened seven doors. Only seven. Remember that."), Do("gohome"), Do("silence", 1.6f),
            Do("sunrise", 2.0f), A("Filter coffee. Hot sweets. Happy Deepavali, Seven. Have you eaten?"), Do("silence", 1.6f),
        };
    }
}
