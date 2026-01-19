using Microsoft.EntityFrameworkCore;
using MisterTicket1.Models;
using MisterTicket1.Enums;
using MisterTicket1.Models.MisterTicket1.Models;
using System.Reflection.Emit;

namespace MisterTicket1.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Venue> Venues => Set<Venue>();
    public DbSet<PricingZone> PricingZones => Set<PricingZone>();
    public DbSet<Seat> Seats => Set<Seat>();
    public DbSet<Event> Events => Set<Event>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<ReservationSeat> ReservationSeats => Set<ReservationSeat>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<AppUser> Users { get; set; }

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        // Index unique sur Email
        b.Entity<AppUser>()
            .HasIndex(u => u.Email)
            .IsUnique();
        b.Entity<Reservation>()
        .HasOne(r => r.User)
        .WithMany()
        .HasForeignKey(r => r.UserId)
        .OnDelete(DeleteBehavior.SetNull);

        b.Entity<ReservationSeat>().HasKey(x => new { x.ReservationId, x.SeatId });
        b.Entity<Seat>().HasIndex(x => new { x.VenueId, x.Row, x.Number }).IsUnique();
        b.Entity<Event>().HasIndex(x => new { x.VenueId, x.Date });

        b.Entity<PricingZone>().Property(x => x.Price).HasPrecision(10, 2);

        // Relation Seat -> PricingZone (nullable)
        b.Entity<Seat>()
            .HasOne(s => s.PricingZone)
            .WithMany(z => z.Seats)
            .HasForeignKey(s => s.PricingZoneId)
            .IsRequired(false);

        // enums en string en base
        foreach (var et in b.Model.GetEntityTypes())
        {
            var enumProps = et.ClrType.GetProperties()
                .Where(p => p.PropertyType.IsEnum ||
                            (Nullable.GetUnderlyingType(p.PropertyType)?.IsEnum ?? false));
            foreach (var p in enumProps)
                b.Entity(et.ClrType).Property(p.Name).HasConversion<string>();
        }
    }
}
