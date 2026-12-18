# FIRST Test Patterns

These Python/pytest examples illustrate patterns. Names such as `client`, `checkout`, `clock`, and `account_factory` represent project-specific dependencies or fixtures; adapt them to the actual code.

## Fast: Replace Slow Boundaries

Bad: a real service makes a unit test slow and dependent on network access.

```python
def test_shipping_total():
    assert checkout.total_with_shipping(100, LiveShippingClient()) == 105
```

Good: supply a small stub at the dependency boundary and assert the observable result.

```python
def test_shipping_total():
    class ShippingStub:
        def quote(self):
            return 5

    assert checkout.total_with_shipping(100, ShippingStub()) == 105
```

Keep real-service verification in separate integration tests when needed.

## Independent: Own Test State

Bad: the second test requires the first test to run successfully.

```python
account = Account(balance=0)

def test_deposit():
    account.deposit(10)
    assert account.balance == 10

def test_withdraw():
    account.withdraw(5)
    assert account.balance == 5
```

Good: each test creates its own account with the required starting balance.

```python
def test_withdraw_reduces_balance(account_factory):
    account = account_factory(balance=10)

    account.withdraw(5)

    assert account.balance == 5
```

Use function-scoped fixtures for mutable resources and restore any global changes during cleanup.

## Repeatable: Control Time

Bad: the test relies on wall-clock timing and a real sleep.

```python
def test_token_expires():
    token = issue_token(ttl_seconds=1)
    time.sleep(1)
    assert token.is_expired()
```

Good: inject a controllable clock and exercise a precise boundary without waiting.

```python
def test_token_expires_at_deadline(clock):
    token = issue_token(ttl_seconds=60, clock=clock)

    clock.advance(seconds=60)

    assert token.is_expired() is True
```

Use fixed random inputs or a controlled generator when randomness affects behavior. Restore environment variables with fixtures that clean up automatically.

## Self-validating: Assert Specific Outcomes

Bad: printed output requires a person to decide whether the test passed.

```python
def test_discount():
    print(discounted_total(100, percent=10))
```

Good: assertions fail automatically when behavior differs from the expected result.

```python
def test_discount_reduces_total_by_ten_percent():
    result = discounted_total(100, percent=10)

    assert result == 90
```

For error behavior, use the framework's specific exception assertion:

```python
def test_withdraw_rejects_insufficient_balance(account_factory):
    account = account_factory(balance=10)

    with pytest.raises(InsufficientFundsError):
        account.withdraw(11)

    assert account.balance == 10
```

Both assertions describe the same behavior: a rejected withdrawal preserves the balance.

## Timely: Cover the Change During the Task

Bad: finish a bug fix and defer its regression test to an unspecified future task.

Good: write a regression test that exposes the reported behavior, confirm failure against the old implementation when practical, apply the fix, and confirm the test passes. If implementation already exists, add the regression test now and report the actual validation sequence.

Limit generated tests to changed or new behavior. Do not add unrelated coverage merely because a neighboring function lacks tests.
