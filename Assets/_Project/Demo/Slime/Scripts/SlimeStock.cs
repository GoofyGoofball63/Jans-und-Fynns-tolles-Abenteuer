using UnityEngine;

namespace Slimes.Demo
{
    /// <summary>Remembers the slimes of a station, because they can merge or be torn apart, and brings them back.</summary>
    public sealed class SlimeStock
    {
        private readonly SlimeBody[] _slimes;
        private readonly SlimeBody[] _copies;
        private readonly Transform _parent;

        /// <summary>Keeps inactive copies of the slimes, so they can be restored later.</summary>
        /// <param name="slimes">Is kept up to date when a slime is replaced.</param>
        public SlimeStock(SlimeBody[] slimes)
        {
            _slimes = slimes;
            _copies = new SlimeBody[slimes.Length];
            _parent = slimes[0].transform.parent;
            var store = new GameObject("Slime Stock");
            store.SetActive(false);
            for (var i = 0; i < slimes.Length; i++)
            {
                _copies[i] = Object.Instantiate(slimes[i], store.transform);
                _copies[i].name = slimes[i].name;
            }
        }

        /// <summary>Brings a slime back if necessary.</summary>
        /// <returns>The slime in its original state, new if it is gone or was mixed with others.</returns>
        public SlimeBody Restore(int index)
        {
            SlimeBody slime = _slimes[index];
            if (slime != null && !slime.IsMerged && !slime.IsMerging)
            {
                return slime;
            }

            return Replace(index);
        }

        /// <summary>Puts a new slime in the place of the old one, whatever has become of that.</summary>
        public SlimeBody Replace(int index)
        {
            SlimeBody slime = _slimes[index];
            if (slime != null)
            {
                Object.Destroy(slime.gameObject);
            }

            SlimeBody copy = _copies[index];
            slime = Object.Instantiate(copy, copy.transform.position, copy.transform.rotation, _parent);
            slime.name = copy.name;
            _slimes[index] = slime;
            return slime;
        }

        /// <summary>Place where a slime stood at the beginning.</summary>
        public Vector3 StartOf(int index)
        {
            return _copies[index].transform.position;
        }
    }
}
