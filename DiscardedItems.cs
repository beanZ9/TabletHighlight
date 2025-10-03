using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace TabletHighlight {
    internal class DiscardedItems {
        private readonly HashSet<int> _hashSet = new HashSet<int>();
        private readonly ReaderWriterLockSlim _lock = new ReaderWriterLockSlim();

        internal bool Add(int hash) {
            _lock.EnterWriteLock();
            try {
                return _hashSet.Add(hash);
            } finally {
                _lock.ExitWriteLock();
            }
        }

        internal bool Contains(int hash) {
            _lock.EnterReadLock();
            try {
                return _hashSet.Contains(hash);
            } finally {
                _lock.ExitReadLock();
            }
        }

        internal void Clear() {
            _lock.EnterWriteLock();
            try {
                _hashSet.Clear();
            } finally {
                _lock.ExitWriteLock();
            }
        }
    }
}
