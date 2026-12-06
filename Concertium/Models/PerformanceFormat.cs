using System.ComponentModel.DataAnnotations;

namespace Concertium.Models
{
    public enum PerformanceFormat
    {
        [Display(Name = "In-Person (IRL)")]
        InPerson = 0,

        [Display(Name = "Online Stream")]
        Online = 1,

        [Display(Name = "Hybrid (IRL + Stream)")]
        Hybrid = 2
    }
}