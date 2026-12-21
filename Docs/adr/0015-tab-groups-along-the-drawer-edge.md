# A drawer holds tab groups side by side along its edge

A **drawer** used to show one tab at a time. The steps the game teaches often need two panels of the same drawer in sight together: the Console while the Programmer writes a chip, the Instruction panel beside the Tech tree. Switching tabs back and forth gets in the way. ADR-0011 left "several groups of tabs in a drawer" for later; this decides it.

A drawer holds one or more **tab groups**, each with its own tabs and its own active tab, laid out along the drawer's edge.

- **Direction**: groups sit side by side, horizontally, in the top and bottom drawers, and stacked, vertically, in the left and right drawers. There is no nested grid; a drawer is one row or one column of groups. The four drawers work the same way.
- **Creating a group**: the player drops a tab on an end of the open drawer's body, where a drop zone lights up. Dropped on a tab bar, a tab joins that group, as dropping on a drawer did before.
- **An empty group disappears**: its neighbours take its place.
- **The drawer is a block**: it folds and resizes as a whole, with all its groups. Clicking the active tab of a group folds the whole drawer. Folded, it shows one strip with the tabs of every group, a separator between groups; a click on a tab opens the whole drawer on that tab, in its group.
- **Shares are proportions**: a handle between two groups sets their share of the drawer's length; the layout stores proportions, never pixels, so a resized drawer or window keeps the split.
- **Minimum size**: no group is smaller than `DrawerLayout.MinimumSize` (120). A drop that would make one smaller is refused (its zone does not light up). There is no maximum number of groups.
- **A panel not shown yet** keeps its place in its group and appears there. A panel never placed goes to the end of the first group of its default drawer.
- **A new career** starts with one group per drawer, as before. An unknown panel id is still dropped on load, and a group it leaves empty is dropped with it.

`DrawerState` holds a list of groups (panel ids, active panel, share) instead of one list of panels and one active panel. The layout is saved in `career.json` with the career (ADR-0011); no migration, since no `v*` tag is published yet (AGENTS.md).

## Considered options

- **Keep one tab at a time and let the player flip**: no new model, but the problem stays.
- **A free grid of groups, nested splits as in a code editor**: the most flexible, but a recursive layout to model, save, drop onto and test, for a need that one row or one column covers.
- **Shares in pixels**: simpler to store, but a window or a drawer resized breaks the split; proportions follow.
- **A group per drawer edge only (more drawers)**: no, the four edges are the screen's whole border.

## Consequences

- `DrawersViewModel.MovePanel` takes a target group, or a new group at an end of a drawer, instead of a `DrawerSide` alone.
- `DrawerViewModel` delegates its tabs to tab group view models; the view draws the groups and the handles between them.
- The minimum size bounds how many groups fit in a drawer of a given size; the drop zones say no by staying dark.
