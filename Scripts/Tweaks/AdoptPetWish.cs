using System;
using System.Collections.Generic;
using XRL;
using XRL.UI;
using XRL.Wish;
using XRL.World;
using XRL.World.AI;

namespace QudTweaker
{
    /// <summary>
    /// Lets an existing save adopt one of the pets offered at character creation.
    /// Vanilla only creates a starting pet while embarking, so saves started before the
    /// Pets of Harvest Dawn DLC was installed can never get one. The pets are DLC
    /// blueprints: without the DLC no blueprint carries the StartingPet tag, and the wish
    /// only explains that there is nothing to adopt. The pet is created exactly the way
    /// vanilla's embark boot handler creates the chosen starting pet; QudTweaker adds no
    /// objects, parts or state of its own.
    /// </summary>
    [HasWishCommand]
    internal static class AdoptPetWish
    {
        private const string StartingPetTag = "StartingPet";

        [WishCommand(Command = "qudtweaker:adopt-pet")]
        public static bool AdoptPet()
        {
            try
            {
                Run();
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "adopt-pet-wish",
                    "Adopting a pet stopped safely at the Wish boundary.",
                    exception);
                Popup.ShowFail("The pet could not be adopted safely. See the QudTweaker log for details.");
            }
            return true;
        }

        private static void Run()
        {
            GameObject player = The.Player;
            if (!QudTweakerFeatureGate.CanRunForPlayer(true, player))
            {
                Popup.ShowFail("Enable QudTweaker gameplay changes before adopting a pet.");
                return;
            }
            if (!player.IsOriginalPlayerBody())
            {
                Popup.ShowFail("Return to your original body before adopting a pet.");
                return;
            }

            Cell playerCell = player.CurrentCell;
            if (playerCell == null || playerCell.ParentZone == null || playerCell.ParentZone.IsWorldMap())
            {
                Popup.ShowFail("Adopt a pet inside a local area, not on the world map.");
                return;
            }

            List<GameObjectBlueprint> pets = GetStartingPets();
            if (pets.Count == 0)
            {
                Popup.Show(
                    "There are no pets to adopt. This wish offers the starting pets from the Pets of Harvest Dawn DLC, which is not installed.");
                return;
            }

            List<string> options = new List<string>(pets.Count + 1);
            for (int index = 0; index < pets.Count; index++)
            {
                options.Add(GetPetName(pets[index]));
            }
            options.Add("Cancel");

            int choice = Popup.PickOption(
                Title: "Adopt a pet",
                Intro: "Choose one of the starting pets offered at character creation. It joins you as a follower, exactly as if you had picked it when you embarked.",
                Options: options,
                AllowEscape: true);
            if (choice < 0 || choice >= pets.Count)
            {
                return;
            }

            GameObjectBlueprint chosen = pets[choice];
            string name = GetPetName(chosen);
            if (Popup.ShowYesNo(
                "Adopt " + name + "?\n\n"
                + "The pet is a Pets of Harvest Dawn creature, so this save will need the DLC installed to load it correctly.")
                != DialogResult.Yes)
            {
                return;
            }

            GameObject pet = Spawn(chosen.Name, player, playerCell);
            QudTweakerLog.Info("Adopted starting pet " + chosen.Name + " for the current save.");
            Popup.Show(pet != null && pet.IsValid()
                ? name + " has joined you."
                : name + " has been called; it appears next to you.");
        }

        private static List<GameObjectBlueprint> GetStartingPets()
        {
            List<GameObjectBlueprint> result = new List<GameObjectBlueprint>();
            List<GameObjectBlueprint> tagged = GameObjectFactory.Factory?.GetBlueprintsWithTag(StartingPetTag, true);
            if (tagged == null)
            {
                return result;
            }
            for (int index = 0; index < tagged.Count; index++)
            {
                if (tagged[index] != null && !string.IsNullOrEmpty(tagged[index].Name))
                {
                    result.Add(tagged[index]);
                }
            }
            return result;
        }

        private static string GetPetName(GameObjectBlueprint blueprint)
        {
            // Character creation shows the PetName tag when present, else the display name.
            return blueprint.GetTag("PetName", blueprint.DisplayName());
        }

        /// <summary>
        /// Mirrors QudSpecificBootHandlersModule's starting-pet creation. Some starting
        /// pets are spawner widgets that create the real follower when they enter a cell
        /// and then remove themselves, so the returned object may already be gone.
        /// </summary>
        private static GameObject Spawn(string blueprint, GameObject player, Cell playerCell)
        {
            GameObject pet = GameObject.Create(blueprint);
            pet.SetIntProperty("NoXP", 1);
            pet.SetAlliedLeader<AllyPet>(player, 0, false);
            pet.MakeActive(false);
            pet.Brain?.GoToPartyLeader();
            if (pet.CurrentCell == null)
            {
                Cell target = playerCell.GetFirstEmptyAdjacentCell(1, 1)
                    ?? playerCell.GetFirstEmptyAdjacentCell(1, 2)
                    ?? playerCell.GetFirstEmptyAdjacentCell(1, 3)
                    ?? playerCell.GetFirstEmptyAdjacentCell(1, 4)
                    ?? playerCell.GetRandomLocalAdjacentCell()
                    ?? playerCell;
                pet.SystemLongDistanceMoveTo(target, null, false, true);
            }
            return pet;
        }
    }
}
