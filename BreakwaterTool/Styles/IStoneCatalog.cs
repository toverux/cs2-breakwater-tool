using System.Collections.Generic;
using BreakwaterTool.Layout;
using Unity.Entities;

namespace BreakwaterTool.Styles;

/// <summary>
/// The stones a style or a look names, as the layout takes them: the game's prefabs and their
/// meshes, or a test's fixture.
/// </summary>
internal interface IStoneCatalog {
  /// <summary>
  /// The prefabs of a list of names, those the game lacks left out.
  /// </summary>
  Entity[] Resolve(IEnumerable<string> names);

  /// <summary>
  /// The stones a choice of prefabs lays, each once, in the choice's order: a stone itself, and a
  /// random prefab the stones it lists.
  /// </summary>
  List<Entity> Expand(IEnumerable<Entity> choice);

  StoneShape Shape(Entity stone);
}
