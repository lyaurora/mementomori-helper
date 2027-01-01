using MementoMori.Ortega.Share.Enums;
using MementoMori.Ortega.Share.Master.Data;

namespace MementoMori.Ortega.Share.Master.Table
{
	public class CharacterPotentialCoefficientTable : TableBase<CharacterPotentialCoefficientMB>
	{
		public CharacterPotentialCoefficientMB GetByInitialRarityAndNowRarity(CharacterRarityFlags initialRarityFlags, CharacterRarityFlags nowRarityFlags)
		{
			foreach (var mb in _datas)
			{
				if (mb.InitialRarityFlags == initialRarityFlags && mb.RarityFlags == nowRarityFlags)
				{
					return mb;
				}
			}

			return null;
		}

		public CharacterPotentialCoefficientTable()
		{
		}
	}
}
