using System.Collections.Generic;
using UnityEngine;

namespace PixelFrontier.Pets
{
    [CreateAssetMenu(menuName = "PixelFrontier/PetDatabase")]
    public class PetDatabaseSO : ScriptableObject
    {
        public List<PetDataSO> pets = new();

        public PetDataSO GetPetById(string petId)
        {
            if (string.IsNullOrEmpty(petId)) return null;
            for (int i = 0; i < pets.Count; i++)
            {
                if (pets[i] != null && pets[i].petId == petId)
                {
                    return pets[i];
                }
            }
            return null;
        }

        public PetDataSO GetPetByEggItemId(string eggItemId)
        {
            if (string.IsNullOrEmpty(eggItemId)) return null;
            for (int i = 0; i < pets.Count; i++)
            {
                if (pets[i] != null && pets[i].eggItemId == eggItemId)
                {
                    return pets[i];
                }
            }
            return null;
        }
    }
}
