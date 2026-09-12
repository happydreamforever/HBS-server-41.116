using System.Data.Entity;
using System.Data.Entity.Infrastructure;

namespace UCS.Database;

public class ucsdbEntities : DbContext
{
	public virtual DbSet<Clan> Clan { get; set; }

	public virtual DbSet<Player> Player { get; set; }

	public ucsdbEntities()
		: base("name=ucsdbEntities")
	{
	}

	protected override void OnModelCreating(DbModelBuilder modelBuilder)
	{
		throw new UnintentionalCodeFirstException();
	}
}
