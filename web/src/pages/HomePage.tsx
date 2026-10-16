import { Link } from 'react-router'
import { useGroups, useMyPeople, usePeople } from '../api/hooks'
import { useAppAbility, useAuth } from '../auth/authContext'
import { Badge, Card, Empty, PageHeader } from '../components/ui'
import { addDaysIso, dayLabel, formatDate, fullName, todayIso } from '../lib/labels'

export function HomePage() {
  const { me } = useAuth()
  const ability = useAppAbility()
  const groups = useGroups()
  const myPeople = useMyPeople()
  const canSeeDetails = ability.can('readDetails', 'Person')
  const newcomers = usePeople({ firstVisitFrom: addDaysIso(todayIso(), -90), pageSize: 10 }, canSeeDetails)

  if (!me) return null
  const myGroupIds = new Set([...me.ledGroupIds, ...me.memberGroupIds])
  const myGroups = (groups.data ?? []).filter((g) => myGroupIds.has(g.id))

  return (
    <>
      <PageHeader title={`Ahoj, ${me.firstName}`} subtitle="Co se děje ve společenství" />
      <div className="grid gap-4 md:grid-cols-2">
        <Card title="Moje skupinky">
          {myGroups.length === 0 ? (
            <Empty>Zatím nejste v žádné skupince.</Empty>
          ) : (
            <ul className="divide-y divide-slate-100">
              {myGroups.map((group) => (
                <li key={group.id} className="flex items-center justify-between py-2">
                  <Link to={`/groups/${group.id}`} className="font-medium text-indigo-700 hover:underline">
                    {group.name}
                  </Link>
                  <span className="text-sm text-slate-500">
                    {me.ledGroupIds.includes(group.id) && <Badge color="indigo">vedu</Badge>}{' '}
                    {group.meetingDay && dayLabel[group.meetingDay]}
                  </span>
                </li>
              ))}
            </ul>
          )}
        </Card>

        <Card title="Lidé, kterým se věnuji">
          {(myPeople.data ?? []).length === 0 ? (
            <Empty>Nikomu se zatím nevěnujete.</Empty>
          ) : (
            <ul className="divide-y divide-slate-100">
              {myPeople.data!.map((person) => (
                <li key={person.id} className="py-2">
                  <Link to={`/people/${person.id}`} className="text-indigo-700 hover:underline">
                    {fullName(person)}
                  </Link>
                </li>
              ))}
            </ul>
          )}
        </Card>

        {canSeeDetails && (
          <Card title="Noví příchozí (posledních 90 dní)" className="md:col-span-2">
            {(newcomers.data?.items ?? []).length === 0 ? (
              <Empty>Nikdo nový.</Empty>
            ) : (
              <ul className="divide-y divide-slate-100">
                {newcomers.data!.items.map((person) => (
                  <li key={person.id} className="flex justify-between py-2 text-sm">
                    <Link to={`/people/${person.id}`} className="text-indigo-700 hover:underline">
                      {fullName(person)}
                    </Link>
                    <span className="text-slate-500">poprvé {formatDate(person.firstVisitOn)}</span>
                  </li>
                ))}
              </ul>
            )}
          </Card>
        )}
      </div>
    </>
  )
}
