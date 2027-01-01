using MementoMori.Ortega.Share.Master.Data;

namespace MementoMori.Ortega.Share.Master.Table
{
	public class CharacterPotentialTable : TableBase<CharacterPotentialMB>
	{
		public CharacterPotentialMB GetByLevelAndSubLevel(long level, long subLevel)
		{
			CharacterPotentialMB fallback = null;
			foreach (var data in _datas)
			{
				if (data.CharacterLevel != level) continue;
				if (data.CharacterSubLevel == subLevel) return data;
				// Sublevel zero normally precedes the exact sublevel in the Master file.
				if (data.CharacterSubLevel == 0) fallback ??= data;
			}

			return fallback;
		}

		public CharacterPotentialTable()
		{
		}
	}
}
