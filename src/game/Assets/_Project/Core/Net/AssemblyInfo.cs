using System.Runtime.CompilerServices;

// Editor tools (API smoke test) call the session plumbing that stays internal to the game.
[assembly: InternalsVisibleTo("Assembly-CSharp-Editor")]
